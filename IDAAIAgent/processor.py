import json
import uuid
from datetime import datetime, timezone

from rules import classify
from azure_openai import enrich_with_gpt


from logger import setup_logger
logger = setup_logger()


# ✅ Severities allowed to be stored
ALLOWED_SEVERITIES = {"WARNING", "CRITICAL", "HIGH"}

# ✅ Severities that REQUIRE GPT enrichment
GPT_REQUIRED_SEVERITIES = {"CRITICAL", "HIGH"}

# map incoming level values to our internal severities
LEVEL_MAP = {
    "WARN": "WARNING", "WARNING": "WARNING",
    "ERR": "CRITICAL", "ERROR": "CRITICAL", "CRITICAL": "CRITICAL",
    "INFO": "INFO", "INFORMATION": "INFO", "DEBUG": "INFO"
}

def _parse_timestamp(raw_timestamp):
    """Return an aware local datetime from various ISO formats; returns None on failure."""
    if not raw_timestamp:
        return None

    s = raw_timestamp.strip()
    if s.endswith("Z"):
        s = s.replace("Z", "+00:00")
    if ("+" not in s[10:]) and ("-" not in s[10:]):
        s = s + "+00:00"

    try:
        utc_dt = datetime.fromisoformat(s)
    except Exception:
        try:
            utc_dt = datetime.fromisoformat(raw_timestamp)
            if utc_dt.tzinfo is None:
                utc_dt = utc_dt.replace(tzinfo=timezone.utc)
        except Exception:
            return None

    if utc_dt.tzinfo is None:
        utc_dt = utc_dt.replace(tzinfo=timezone.utc)

    return utc_dt.astimezone()


def _maybe_enrich_gpt(message, severity):
    """Run GPT enrichment only for required severities and return JSON string or None."""
    if severity not in GPT_REQUIRED_SEVERITIES:
        return None

    try:
        logger.info(f"Message: {message}")
        gpt_result = enrich_with_gpt(message)
        return json.dumps(gpt_result)
    except Exception as e:
        logger.warning("GPT enrichment failed: %s", e)
        return None


def _build_doc(doc_id, workstation, local_dt, message, severity, category, gpt_json):
    processed_utc_dt = datetime.now(timezone.utc)
    processed_local_dt = processed_utc_dt.astimezone()

    return {
        "id": doc_id,
        "workstation": workstation,
        "log_datetime": local_dt.isoformat(),
        "message": message,
        "ai_analysis": {
            "severity": severity,
            "category": category,
            "processed_datetime": processed_local_dt.isoformat(),
            "gpt_enrichment": gpt_json
        }
    }

def process_legacy_log(source):
    """Process legacy ida-logs-* format (keeps original behavior)."""
    workstation = source.get("workstation") or source.get("machineName")
    raw_timestamp = source.get("@timestamp")
    message = source.get("message", "")
    if not message or not raw_timestamp:
        return None

    level_raw = source.get("level")
    severity = LEVEL_MAP.get(str(level_raw).upper()) if level_raw else None

    category = source.get("classification") or source.get("log_type")
    if not severity: # this is currently being ignored most of the times. we will need to find a more intelligent wa to classify the logs.
        severity, inferred_category = classify(message)
        category = category or inferred_category

    if severity not in ALLOWED_SEVERITIES:
        return None

    local_dt = _parse_timestamp(raw_timestamp)
    if not local_dt:
        return None

    gpt_json = _maybe_enrich_gpt(message, severity)
    doc_id = source.get("idempotencyKey") or str(uuid.uuid4())

    return _build_doc(doc_id, workstation, local_dt, message, severity, category, gpt_json)


def process_mais_log(source):
    """Process MAIS ida-logs-mais-* format."""
    # MAIS provides idempotencyKey and machineName fields; prefer them
    workstation = source.get("workstation") or source.get("machineName")
    raw_timestamp = source.get("@timestamp") or source.get("timestamp")
    message = source.get("message", "")
    if not message or not raw_timestamp:
        return None

    # MAIS commonly provides 'level'
    level_raw = source.get("level")
    severity = LEVEL_MAP.get(str(level_raw).upper()) if level_raw else None

    # MAIS may include classification or log_type
    category = source.get("classification") or source.get("log_type") or source.get("templateId")

    if not severity: # this is currently being ignored most of the times. we will need to find a more intelligent wa to classify the logs.
        severity, inferred_category = classify(message)
        category = category or inferred_category

    if severity not in ALLOWED_SEVERITIES:
        return None

    local_dt = _parse_timestamp(raw_timestamp)
    if not local_dt:
        return None

    gpt_json = _maybe_enrich_gpt(message, severity)
    doc_id = source.get("idempotencyKey") or str(uuid.uuid4())

    return _build_doc(doc_id, workstation, local_dt, message, severity, category, gpt_json)


def process_log(hit):
    """Dispatcher: detect format and delegate to the specific processor."""
    source = hit.get("_source", {}) if isinstance(hit, dict) else {}
    if not source:
        return None

    # simple detection: MAIS documents include idempotencyKey (or appId)
    if source.get("idempotencyKey") or source.get("appId"):
        return process_mais_log(source)

    # fallback to legacy handler
    return process_legacy_log(source)