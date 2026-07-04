from elasticsearch import Elasticsearch
import json
import os

from logger import setup_logger
from config import ES_URL, RAW_INDEX, AI_INDEX   # ? IMPORT CONFIG

logger = setup_logger()

# -----------------------------------------------------------------------------
# ? Elasticsearch Client (from config)
# -----------------------------------------------------------------------------

es = Elasticsearch(
    ES_URL,
    request_timeout=30,
    max_retries=3,
    retry_on_timeout=True
)

# -----------------------------------------------------------------------------
# ? State Management (single file)
# -----------------------------------------------------------------------------

STATE_FILE = "state.json"


def get_last_ts():
    """Read last processed timestamp"""
    if not os.path.exists(STATE_FILE):
        return None

    try:
        with open(STATE_FILE, "r") as f:
            return json.load(f).get("ts")
    except Exception:
        return None


def save_last_ts(ts):
    """Save last processed timestamp"""
    try:
        with open(STATE_FILE, "w") as f:
            json.dump({"ts": ts}, f)
    except Exception as e:
        logger.error(f"Failed to save state: {e}")


# -----------------------------------------------------------------------------
# ? Fetch logs from Elasticsearch
# -----------------------------------------------------------------------------

def fetch_new_logs(last_seen_ts, last_seen_id=None):
    """
    Fetch new raw logs using keyset-friendly sorting.
    - If last_seen_id is None: use the original simple range query (gt).
    - If last_seen_id is provided: use a should-clause that allows
      items with timestamp > last_seen_ts OR (timestamp >= last_seen_ts AND _id > last_seen_id).
    """
    try:
        sort = [{"@timestamp": "asc"}, {"_id": "asc"}]

        if last_seen_id:
            body = {
                "size": 50,
                "sort": sort,
                "query": {
                    "bool": {
                        "should": [
                            { "range": { "@timestamp": { "gt": last_seen_ts } } },
                            {
                                "bool": {
                                    "must": [
                                        { "range": { "@timestamp": { "gte": last_seen_ts } } },
                                        { "range": { "_id": { "gt": last_seen_id } } }
                                    ]
                                }
                            }
                        ]
                    }
                }
            }
        else:
            body = {
                "size": 50,
                "sort": sort,
                "query": {
                    "range": {
                        "@timestamp": {
                            "gt": last_seen_ts
                        }
                    }
                }
            }

        response = es.search(
            index=RAW_INDEX,
            body=body
        )

        return response["hits"]["hits"]

    except Exception as e:
        logger.exception(f"? Fetch logs failed: {e}")
        return []


# -----------------------------------------------------------------------------
# ? Save enriched logs
# -----------------------------------------------------------------------------
# ✅ DETERMINISTIC DOCUMENT IDs FOR DEDUPLICATION
# ================================================================
# When save_enriched_log stores a document, it uses the 'id' field from the
# enriched document as the Elasticsearch _id (unique document identifier).
#
# PURPOSE:
# --------
# 1. MAIS logs (new format):
#    - Source includes 'idempotencyKey': a globally unique identifier from the
#      originating system (e.g., CRIMS). We use this as ES _id.
#    - BENEFIT: If the same MAIS event is processed twice (restart, reprocessing),
#      Elasticsearch will UPSERT (update) the existing document instead of creating
#      a duplicate. This prevents duplicates in ai-processed-logs.
#
# 2. Legacy logs (ida-logs-* format):
#    - Source typically lacks 'idempotencyKey'. Processor generates a UUID.
#    - BENEFIT: Still deterministic per run; legacy events remain compatible.
#
# HOW IT WORKS:
# ----------------
# In processor.py:
#   MAIS:    doc_id = source.get("idempotencyKey") or str(uuid.uuid4())
#   Legacy:  doc_id = source.get("idempotencyKey") or str(uuid.uuid4())
#
# In es_client.py (below):
#   If doc_id is present, pass it as 'id' parameter to es.index(..., id=doc_id, ...)
#   This ensures ES uses that ID; without 'id', ES auto-generates a random one.
#
# EXAMPLE UPSERT SCENARIO:
# --------
# 1. Agent processes MAIS event with idempotencyKey="ABC123" → saved as ES doc _id="ABC123"
# 2. Agent crashes and restarts
# 3. Agent reprocesses same event (from last_ts window) → same idempotencyKey="ABC123"
# 4. Processor creates enriched doc with doc_id="ABC123"
# 5. es.index() with id="ABC123" UPDATES the existing document, not duplicate
#
# WITHOUT deterministic IDs: same event would create multiple ES docs (duplication)
# WITH deterministic IDs: same event always maps to same ES _id (safe idempotency)
#
# ================================================================
def save_enriched_log(doc):
    try:
        logger.info(f"Saving log ID: {doc.get('id')}")

        doc_id = doc.get("id")
        if doc_id:
            es.index(
                index=AI_INDEX,
                id=doc_id,
                document=doc,
                request_timeout=30
            )
        else:
            es.index(
                index=AI_INDEX,
                document=doc,
                request_timeout=30
            )

    except Exception as e:
        logger.exception(f"? ES Save Failed: {e}")