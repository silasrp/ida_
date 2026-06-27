def classify(message: str):
    msg = message.lower()

    # ? 1. FORCE INFO for known safe patterns (HIGHEST PRIORITY)
    info_override_keywords = [
        "recordlatency.recordlatency",
        "confirmcachepushed:"
    ]

    if any(k in msg for k in info_override_keywords):
        return "INFO", "Normal Operation log"

    # ? 2. CRITICAL errors
    if any(x in msg for x in ["exception", "error", "failed", "crash"]):
        return "CRITICAL", "Unhandled application error"

    # ? 3. AUTH / SECURITY issues
    if any(x in msg for x in ["unauthorized", "forbidden", "auth"]):
        return "HIGH", "Authentication / authorization failure"

    # ? 4. Performance warnings
    if any(x in msg for x in ["timeout", "slow", "latency", "warning"]):
        return "WARNING", "Performance Issue"

    # ? 5. Default
    return "INFO", "Normal Operation log"

# def classify(message: str):
#     msg = message.lower()
 
#     if any(x in msg for x in ["exception", "error", "failed", "crash"]):
#         return "CRITICAL", "Unhandled application error"
 
#     if any(x in msg for x in ["timeout", "slow", "latency"]):
#         return "WARNING", "Performance Issue"
 
#     if any(x in msg for x in ["unauthorized", "forbidden", "auth"]):
#         return "HIGH", "Authentication / authorization failure"
 
#     return "INFO", "Normal Operation log"

