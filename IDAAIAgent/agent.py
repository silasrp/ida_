import os
import sys
import time
import traceback
import logging
from datetime import datetime, timedelta, timezone
from concurrent.futures import ThreadPoolExecutor, as_completed
 
import win32serviceutil
import win32service
import win32event
import servicemanager
 
from dotenv import load_dotenv
 
from es_client import fetch_new_logs, save_enriched_log
from processor import process_log
from logger import setup_logger
 
 
# ---------------------------------------------------------------------
# PATH & LOGGING (CRITICAL FOR WINDOWS SERVICE)
# ---------------------------------------------------------------------
print("✅ NEW VERSION LOADED - build 2026-05-07")
if getattr(sys, "frozen", False):
    BASE_DIR = os.path.dirname(sys.executable)
else:
    BASE_DIR = os.path.dirname(os.path.abspath(__file__))
 
LOG_DIR = os.path.join(BASE_DIR, "logs")
os.makedirs(LOG_DIR, exist_ok=True)
 
# Load .env explicitly (services DO NOT auto-load)
load_dotenv(os.path.join(BASE_DIR, ".env"))
 
logger = setup_logger(log_dir=LOG_DIR)
logger.info("BASE_DIR = %s", BASE_DIR)
logger.info("LOG_DIR  = %s", LOG_DIR)
  
 
# ---------------------------------------------------------------------
# CONFIG
# ---------------------------------------------------------------------
 
POLL_INTERVAL_SECONDS = 1
WINDOW_SECONDS = 20
MAX_WORKERS = 6
 
 
# ---------------------------------------------------------------------
# WORKER FUNCTION
# ---------------------------------------------------------------------
 
def process_and_save(hit):
    try:
        enriched = process_log(hit)
        logger.info(f"Enriched: {enriched}")
        if enriched:
            save_enriched_log(enriched)
            time.sleep(0.05)
            logger.info(
                "Saved log | severity=%s | workstation=%s",
                enriched["ai_analysis"]["severity"],
                enriched.get("workstation"),
            )
    except Exception as e:
        logger.exception("IDA AI Agent Worker error: %s", e)
 
 
# ---------------------------------------------------------------------
# AGENT LOOP (SERVICE‑SAFE)
# ---------------------------------------------------------------------
 
def run_agent(stop_event):
    logger.info("✅ IDA AI Log Agent started")
 
    while True:
        # ✅ Correct stop check for Windows Service
        rc = win32event.WaitForSingleObject(stop_event, 0)
        if rc == win32event.WAIT_OBJECT_0:
            break
 
        try:
            now_utc = datetime.now(timezone.utc)
            process_local_dt = now_utc.astimezone()
            from_ts = (process_local_dt - timedelta(
                seconds=WINDOW_SECONDS)).isoformat()
 
            logger.info("Fetching raw logs after %s", from_ts)
 
            logs = fetch_new_logs(from_ts)
            logger.info("Fetched %d logs", len(logs))
 
            if logs:
                with ThreadPoolExecutor(max_workers=MAX_WORKERS) as executor:
                    futures = [
                        executor.submit(process_and_save, hit)
                        for hit in logs
                    ]
                    for future in as_completed(futures):
                        future.result()
 
        except Exception:
            logger.exception("IDA AI Log Agent loop error")
 
        # ✅ Service‑friendly sleep with stop awareness
        rc = win32event.WaitForSingleObject(
            stop_event, POLL_INTERVAL_SECONDS * 1000
        )
        if rc == win32event.WAIT_OBJECT_0:
            break
 
    logger.info("🛑 IDA AI Log Agent stopped cleanly")
 
 
# ---------------------------------------------------------------------
# WINDOWS SERVICE WRAPPER
# ---------------------------------------------------------------------
 
class AILogAgentService(win32serviceutil.ServiceFramework):
 
    _svc_name_ = "IDAAILogAgent"
    _svc_display_name_ = "IDA AI Log Agent Service"
    _svc_description_ = "Continuously fetches, enriches, and stores logs"
 
    def __init__(self, args):
        super().__init__(args)
        self.stop_event = win32event.CreateEvent(None, 0, 0, None)
 
    def SvcStop(self):
        self.ReportServiceStatus(win32service.SERVICE_STOP_PENDING)
        logger.info("IDA AI Log Agent Service stop requested")
        win32event.SetEvent(self.stop_event)
 
    def SvcDoRun(self):
        servicemanager.LogInfoMsg("IDA AI Log Agent service started")
        try:
            run_agent(self.stop_event)
        except Exception:
            logger.error("IDA AI Log Agent Fatal service error:\n%s",
                         traceback.format_exc())
            raise
 
 
# ---------------------------------------------------------------------
# ENTRY POINT (MANDATORY)
# ---------------------------------------------------------------------
 
if __name__ == "__main__":
    win32serviceutil.HandleCommandLine(AILogAgentService)

# import requests
# import json
# import time

# # -----------------------------------------------------------------------------
# # ✅ CYBERARK FUNCTIONS (INLINE - NO IMPORTS)
# # -----------------------------------------------------------------------------

# def get_mule_client_secret_cyberark(account_name):
#     try:
#         cyberark_app_id = "Azure_OpenAI_API_Dev_APP"
#         reason_for_checkout = "Automated checkout to get client secret"
#         cyberark_safe_name = "Azure_OpenAI_API_Dev"

#         cyberark_api_url = (
#             f"https://cyberark.mfs.com/AIMWebService/api/accounts"
#             f"?AppID={cyberark_app_id}"
#             f"&Reason={reason_for_checkout}"
#             f"&Query=Safe={cyberark_safe_name};Object={account_name}"
#         )

#         res = requests.get(cyberark_api_url, timeout=10)
#         res.raise_for_status()

#         print("✅ Retrieved Mule client secret from CyberArk")
#         return res.json()["Content"]

#     except Exception as e:
#         print(f"❌ CyberArk mule secret error: {e}")
#         return None


# def get_aoai_key_cyberark(account_name):
#     try:
#         cyberark_app_id = "Azure_OpenAI_API_Dev_APP"
#         reason_for_checkout = "Get AOAI API key"
#         cyberark_safe_name = "Azure_OpenAI_API_Dev"

#         cyberark_api_url = (
#             f"https://cyberark.mfs.com/AIMWebService/api/accounts"
#             f"?AppID={cyberark_app_id}"
#             f"&Reason={reason_for_checkout}"
#             f"&Query=Safe={cyberark_safe_name};Object={account_name}"
#         )

#         res = requests.get(cyberark_api_url, timeout=10)
#         res.raise_for_status()

#         print("✅ Retrieved AOAI API key from CyberArk")
#         return res.json()["Content"]

#     except Exception as e:
#         print(f"❌ CyberArk AOAI key error: {e}")
#         return None


# # -----------------------------------------------------------------------------
# # ✅ CONFIG (ALL INLINE)
# # -----------------------------------------------------------------------------

# mule_openai_api_client_id = "dc-g7ap1ke6s9t60lpjtwlvppvbi"

# cyberark_mule_account_name = "STAGE_MULE_AOAI_API_CLIENT_ID_dc-g7ap1ke6s9t60lpjtwlvppvbi"
# cyberark_aoai_object_name = "APIKEY_mfs-ai-svcs-api-stg"

# model_deployment_name = "deploy-gpt-5-4"
# open_ai_model_version = "2024-12-01-preview"
# is_web_search = False   # ✅ toggle

# # ✅ Fetch secrets ONCE (important for performance)
# mule_openai_api_client_secret = get_mule_client_secret_cyberark(cyberark_mule_account_name)
# open_ai_api_key = get_aoai_key_cyberark(cyberark_aoai_object_name)


# # -----------------------------------------------------------------------------
# # ✅ URL BUILDER
# # -----------------------------------------------------------------------------

# def build_url():
#     base = "https://apigateway-stage.mfs.com/ECP/git-aoai-sapi/v1/chat-completions"

#     if is_web_search:
#         return f"{base}?deploymentId={model_deployment_name}&apiKey={open_ai_api_key}&apiVersion={open_ai_model_version}&websearch=yes"
#     else:
#         return f"{base}?deploymentId={model_deployment_name}&apiKey={open_ai_api_key}&apiVersion={open_ai_model_version}"


# # -----------------------------------------------------------------------------
# # ✅ MAIN FUNCTION (THIS IS WHAT YOU CALL)
# # -----------------------------------------------------------------------------

# def enrich_with_gpt(message, retries=2):
#     """
#     ✅ Calls Mule → Azure OpenAI
#     ✅ Thread-safe
#     ✅ Timeout + retry enabled
#     ✅ Returns JSON or fallback
#     """

#     url = build_url()

#     system_message = "You are an AI assistant that analyzes logs."

#     user_prompt = f"""
# Return STRICT JSON only:
# category, severity, summary, root_cause, recommended_actions

# Log: {message}
# """

#     is_gpt5_model = model_deployment_name in ["deploy-gpt-5", "deploy-gpt-5-4"]
#     is_gpt4o_model = model_deployment_name == "deploy-gpt-4o"

#     # ✅ Build payload
#     if is_web_search:
#         payload = {
#             "prompt": user_prompt
#         }

#     elif is_gpt5_model:
#         payload = {
#             "messages": [
#                 {"role": "system", "content": system_message},
#                 {"role": "user", "content": user_prompt}
#             ],
#             "maxCompletionTokens": 16384,
#             "temperature": 1
#         }

#     elif is_gpt4o_model:
#         payload = {
#             "messages": [
#                 {"role": "system", "content": system_message},
#                 {"role": "user", "content": user_prompt}
#             ],
#             "maxTokens": 4096,
#             "temperature": 0.2,
#             "topP": 0.95
#         }

#     else:
#         return {"error": "unsupported model"}

#     headers = {
#         "client_id": mule_openai_api_client_id,
#         "client_secret": mule_openai_api_client_secret,
#         "Content-Type": "application/json"
#     }

#     # ✅ RETRY LOOP
#     for attempt in range(retries + 1):
#         try:
#             response = requests.post(
#                 url,
#                 headers=headers,
#                 json=payload,
#                 timeout=10   # ✅ prevents hanging threads
#             )

#             response.raise_for_status()
#             response_json = response.json()

#             # ✅ Extract response
#             if is_web_search:
#                 message_output = next(
#                     (item for item in response_json.get("output", [])
#                      if item.get("type") == "message"),
#                     None
#                 )

#                 if not message_output:
#                     return None

#                 text = message_output["content"][0]["text"]

#             else:
#                 text = response_json["choices"][0]["message"]["content"]

#             # ✅ Parse JSON safely
#             try:
#                 return json.loads(text)
#             except:
#                 return {"raw_response": text}

#         except requests.exceptions.Timeout:
#             print(f"⚠️ GPT timeout attempt {attempt + 1}")
#             time.sleep(2)

#         except Exception as e:
#             print(f"❌ GPT error: {e}")
#             return {"error": str(e)}

#     return {"error": "timeout"}


# # ✅ TEST CALL (same file execution)
# if __name__ == "__main__":
    
#     test_message = "30 } recordLatency.recordLatency [1] EM: 88.0595 ET: 00:00:00.0880000 [wscall xid=86cf52a6 op=invoke] /crts/wsi/LogonPrivate/recordLatency -"

#     print("▶ Calling enrich_with_gpt...")
    
#     result = enrich_with_gpt(test_message)

#     print("✅ GPT Response:")
#     print(json.dumps(result, indent=2))
