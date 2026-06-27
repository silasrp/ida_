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

def fetch_new_logs(last_seen_ts):
    try:
        response = es.search(
            index=RAW_INDEX,   # ? from config
            body={
                "size": 50,
                "sort": [{"@timestamp": "asc"}],
                "query": {
                    "range": {
                        "@timestamp": {
                            "gt": last_seen_ts
                        }
                    }
                }
            }
        )

        return response["hits"]["hits"]

    except Exception as e:
        logger.exception(f"? Fetch logs failed: {e}")
        return []


# -----------------------------------------------------------------------------
# ? Save enriched logs
# -----------------------------------------------------------------------------

def save_enriched_log(doc):
    try:
        logger.info(f"Saving log ID: {doc.get('id')}")

        es.index(
            index=AI_INDEX,   # ? from config
            document=doc,
            request_timeout=30
        )

    except Exception as e:
        logger.exception(f"? ES Save Failed: {e}")

# from elasticsearch import Elasticsearch
# import json, os
# from config import ES_URL, RAW_INDEX, AI_INDEX   # ? IMPORT CONF
# from logger import setup_logger
# logger = setup_logger()

# # Initialize Elasticsearch client

# es = Elasticsearch(
#     ES_URL,
#     request_timeout=30,     # ? Increase timeout
#     max_retries=3,
#     retry_on_timeout=True
# )


# STATE_FILE = "state.json"

# def get_last_ts():
#     if not os.path.exists(STATE_FILE):
#         return None
#     return json.load(open(STATE_FILE)).get("ts")

# def save_last_ts(ts):
#     json.dump({"ts": ts}, open(STATE_FILE, "w"))

# # def fetch_new_logs():
# #     return es.search(
# #         index="ida-logs-*",
# #         body={"size": 20, "sort": [{"@timestamp": "asc"}]}
# #     )["hits"]["hits"]
# def fetch_new_logs(last_seen_ts):
#     response = es.search(
#         index=RAW_INDEX,
#         body={
#             "size": 50,
#             "sort": [{"@timestamp": "asc"}],
#             "query": {
#                 "range": {
#                     "@timestamp": {
#                         "gt": last_seen_ts
#                     }
#                 }
#             }
#         }
#     )
#     return response["hits"]["hits"]

# def save_enriched_log(doc):
#     try:
#         logger.info(f"Save Enriched: {doc.get('id')}")

#         es.index(
#             index=AI_INDEX,
#             document=doc,
#             request_timeout=30   # ? increase per-call timeout
#         )

#     except Exception as e:
#         logger.exception(f"? ES Save Failed: {e}")

#     def save_last_ts(timestamp):
#        with open("last_ts.txt", "w") as f:
#         f.write(timestamp)
 
# def load_last_ts():
#     try:
#         with open("last_ts.txt") as f:
#             return f.read().strip()
#     except FileNotFoundError:
#         return None


 
