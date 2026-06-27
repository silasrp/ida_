import logging
from logging.handlers import TimedRotatingFileHandler
from pathlib import Path
import os

def setup_logger(
    log_dir="logs",
    logger_name="ai_log_agent",
    level=logging.INFO
):
    log_path = Path(log_dir)
    log_path.mkdir(parents=True, exist_ok=True)

    logger = logging.getLogger(logger_name)
    logger.setLevel(level)

    if logger.handlers:
        return logger

    # ? FORCE UTF-8 ENCODING (FIX)
    handler = TimedRotatingFileHandler(
        filename=os.path.join(log_dir, "agent.log"),
        when="midnight",
        interval=1,
        backupCount=30,
        encoding="utf-8",   # ? CRITICAL FIX
        utc=False
    )

    handler.suffix = "%Y-%m-%d.log"

    formatter = logging.Formatter(
        "%(asctime)s | %(levelname)s | %(threadName)s | %(message)s",
        datefmt="%Y-%m-%d %H:%M:%S"
    )

    handler.setFormatter(formatter)
    logger.addHandler(handler)

    # ? Console handler (safe too)
    console = logging.StreamHandler()
    console.setFormatter(formatter)
    logger.addHandler(console)

    return logger