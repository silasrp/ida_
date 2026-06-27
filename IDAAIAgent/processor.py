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

def process_log(hit):
    source = hit.get("_source", {})

    workstation = source.get("workstation")
    raw_timestamp = source.get("@timestamp")
    message = source.get("message", "")

    if not message or not raw_timestamp:
        return None

    # ✅ Rule-based classification
    severity, category = classify(message)

    # ✅ Reject unwanted severities entirely
    if severity not in ALLOWED_SEVERITIES:
        return None

    # ✅ Parse ES UTC timestamp
    utc_dt = datetime.fromisoformat(raw_timestamp.replace("Z", "+00:00"))

    # ✅ Convert to local timezone (DST-safe)
    local_dt = utc_dt.astimezone()

    # ✅ Default: NO GPT enrichment
    gpt_result_json = None

    # ✅ Only CRITICAL / HIGH hit GPT
    if severity in GPT_REQUIRED_SEVERITIES:
        try:
            logger.info(f"Message: {message}")
            gpt_result = enrich_with_gpt(message)
            gpt_result_json = json.dumps(gpt_result)
        except Exception as e:
            print("❌ GPT enrichment failed:", str(e))
            gpt_result_json = None

    # ✅ Processing timestamps
    processed_utc_dt = datetime.now(timezone.utc)
    processed_local_dt = processed_utc_dt.astimezone()

    # ✅ Final document
    return {
        "id": str(uuid.uuid4()),
        "workstation": workstation,
        "log_datetime": local_dt.isoformat(),
        "message": message,
        "ai_analysis": {
            "severity": severity,
            "category": category,
            "processed_datetime": processed_local_dt.isoformat(),
            "gpt_enrichment": gpt_result_json  # ✅ null for INFO/WARNING
        }
    }