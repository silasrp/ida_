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
 
from es_client import fetch_new_logs, save_enriched_log, get_last_ts, save_last_ts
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
        rc = win32event.WaitForSingleObject(stop_event, 0)
        if rc == win32event.WAIT_OBJECT_0:
            break

        try:
            last_saved_ts = get_last_ts()
            if last_saved_ts:
                from_ts = last_saved_ts
                # For now, we don't persist last_id across restarts; 
                # this means small overlap on restart but safe
                from_id = None
            else:
                now_utc = datetime.now(timezone.utc)
                process_local_dt = now_utc.astimezone()
                from_ts = (process_local_dt - timedelta(seconds=WINDOW_SECONDS)).isoformat()
                from_id = None

            logger.info("Fetching raw logs after ts=%s, id=%s", from_ts, from_id or "any")

            logs = fetch_new_logs(from_ts, from_id)
            logger.info("Fetched %d logs", len(logs))

            if logs:
                with ThreadPoolExecutor(max_workers=MAX_WORKERS) as executor:
                    futures = [
                        executor.submit(process_and_save, hit)
                        for hit in logs
                    ]
                    for future in as_completed(futures):
                        future.result()

                # track max timestamp AND last _id for deterministic pagination
                max_ts_dt = None
                last_id = None
                for hit in logs:
                    try:
                        ts = hit.get("_source", {}).get("@timestamp")
                        es_id = hit.get("_id")
                        if not ts:
                            continue
                        s = ts.strip()
                        if s.endswith("Z"):
                            s = s.replace("Z", "+00:00")
                        if ("+" not in s[10:]) and ("-" not in s[10:]):
                            s = s + "+00:00"
                        dt = datetime.fromisoformat(s)
                        if dt.tzinfo is None:
                            dt = dt.replace(tzinfo=timezone.utc)
                        dt_utc = dt.astimezone(timezone.utc)
                        
                        # update max if later, or if same timestamp use later _id
                        if (max_ts_dt is None) or (dt_utc > max_ts_dt):
                            max_ts_dt = dt_utc
                            last_id = es_id
                        elif dt_utc == max_ts_dt and es_id and (last_id is None or es_id > last_id):
                            last_id = es_id
                    except Exception:
                        continue

                if max_ts_dt:
                    save_last_ts(max_ts_dt.isoformat())

        except Exception:
            logger.exception("IDA AI Log Agent loop error")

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

