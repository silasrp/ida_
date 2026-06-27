import { useEffect, useMemo, useState } from "react";
import {
    Box,
    Card,
    CardContent,
    Typography,
    Divider,
    List,
    ListItem,
    Chip,
} from "@mui/material";
import { keyframes } from "@mui/system";
import { getLogById } from "../api/dashboardApi";

interface Props {
    logId: string | null;
}

type Enrichment = {
    summary?: string;
    root_cause?: string;
    recommended_actions?: string[];
};

/* ------------------ Glow animation for CRITICAL ------------------ */
const criticalGlow = keyframes`
  0%   { box-shadow: 0 0 6px rgba(239, 68, 68, 0.45); }
  50%  { box-shadow: 0 0 16px rgba(239, 68, 68, 0.95); }
  100% { box-shadow: 0 0 6px rgba(239, 68, 68, 0.45); }
`;

/* ------------------ Parse GPT enrichment (object/string/double-encoded) ------------------ */
function parseGpt(input: any): Enrichment | null {
    if (!input) return null;
    try {
        if (typeof input === "object") return input;
        if (typeof input === "string") {
            let parsed: any = JSON.parse(input);
            if (typeof parsed === "string") parsed = JSON.parse(parsed);
            return parsed && typeof parsed === "object" ? parsed : null;
        }
    } catch {
        return null;
    }
    return null;
}

/* ------------------ Smart mock enrichment fallback ------------------ */
function buildSmartMock(log: any): Enrichment {
    const msg: string = log?.message ?? "";
    //const severity: string = log?.ai_analysis?.severity ?? "UNKNOWN";
    //const category: string = log?.ai_analysis?.category ?? "Uncategorized";

    // Endpoint patterns like: op=invoke] /crts/wsi/...  OR any /a/b/c pattern
    const endpointMatch =
        msg.match(/\bop=invoke\]\s+(\/\S+)/i) ||
        msg.match(/\s(\/[\w.-]+(?:\/[\w.-]+)+)/);

    const endpoint = endpointMatch?.[1];

    // EM: 88.9409
    const emMatch = msg.match(/\bEM[:=]?\s*([0-9]+(?:\.[0-9]+)?)/i);

    // ? FIXED REGEX: ET: 00:00:00.0880000
    const etMatch = msg.match(/\bET[:=]?\s*([0-9:.]+)/i);

    const xidMatch = msg.match(/\bxid=([a-f0-9-]+)/i);

    const emVal = emMatch ? Number(emMatch[1]) : null;
    const etVal = etMatch ? etMatch[1] : null;
    const xid = xidMatch?.[1];

    const hasLatencyMetrics = Boolean(emMatch || etMatch) && Boolean(endpoint);

    // Detect malformed patterns from your examples:
    // 1) message contains " { " and doesn't include EM/ET
    // 2) duplicate "recordLatency.recordLatency"
    // 3) "-<uuid>" (a dash right before uuid)
    const hasOpeningBrace = msg.includes("{");
    //const hasClosingBrace = msg.includes("}");
    const hasEmOrEt = /(\bEM\b|\bET\b)/i.test(msg);
    const hasDuplicateMetric = /recordLatency\.recordLatency/i.test(msg);
    const hasDashUuid = /-\s*[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/i.test(
        msg
    );

    const looksMalformed =
        (hasOpeningBrace && !hasEmOrEt) ||
        (hasDuplicateMetric && !hasEmOrEt) ||
        hasDashUuid;

    /* ---------- MALFORMED CLASS (matches your samples) ---------- */
    if (looksMalformed) {
        const short = msg.length > 140 ? msg.slice(0, 140) + "�" : msg;

        return {
            summary: `Malformed latency metric log entry detected${xid ? ` (xid=${xid})` : ""
                }: "${short}"`,
            root_cause:
                "Incorrect log formatting or serialization (likely a mis-specified logger template) is producing partially structured lines (unbalanced braces, duplicated metric tokens, and/or a stray '-' prefix before the UUID). This can break parsers and obscure intended fields (value, count, correlationId, units).",
            recommended_actions: [
                "Review and correct the logging format string/template for recordLatency; prefer structured key-value logging (JSON).",
                "Remove redundant metric name repetition and ensure braces/placeholders are balanced.",
                "Emit explicit field names and units (e.g., latency_ms, count, correlation_id, endpoint, operation).",
                "Add schema validation or log-format unit tests/CI checks to catch malformed entries early.",
                "Verify downstream ingestion/parsers and dashboards after the format is fixed.",
            ],
        };
    }

    /* ---------- NORMAL LATENCY CLASS (matches your samples) ---------- */
    if (hasLatencyMetrics) {
        const msText = emVal !== null ? `~${Math.round(emVal)} ms (EM ${emVal})` : "timing recorded";
        const etText = etVal ? `; ET ${etVal}` : "";
        const xidText = xid ? ` (xid=${xid})` : "";

        return {
            summary: `Web service call to ${endpoint} completed in ${msText}${etText}.${xidText}`,
            root_cause:
                "No issue detected; this entry appears to be a routine latency/telemetry log for a normal invoke operation.",
            recommended_actions: [
                "No immediate action required if this latency is within your SLA/SLO thresholds.",
                "Monitor latency trends and establish thresholds/alerts based on baseline behavior.",
                xid
                    ? `Correlate related logs using xid=${xid} if investigating end-to-end slowness.`
                    : "Correlate related logs by timestamp if investigating end-to-end slowness.",
            ],
        };
    }

    /* ---------- GENERIC FALLBACK ---------- */
    return {
        summary:
            "AI enrichment is not available for this log yet. Showing best-effort analysis based on the message content.",
        root_cause:
            "Insufficient structured patterns detected (no endpoint/EM/ET and no clear error signature).",
        recommended_actions: [
            "Review the raw message and surrounding logs for additional context.",
            "Standardize logging format (structured JSON) to improve automatic analysis.",
        ],
    };
}

export default function AIInsights({ logId }: Props) {
    const [log, setLog] = useState<any | null>(null);
    const [loading, setLoading] = useState(false);

    const hintText = useMemo(
        () => "Auto-generated insights (GPT enrichment not available)",
        []
    );

    useEffect(() => {
        if (!logId) {
            setLog(null);
            return;
        }

        const load = async () => {
            try {
                setLoading(true);
                const res = await getLogById(logId);
                setLog(res?.data ?? null);
            } catch (e) {
                console.error("Failed to load AI Insights", e);
                setLog(null);
            } finally {
                setLoading(false);
            }
        };

        load();
    }, [logId]);

    /* ------------------ States ------------------ */
    if (loading) {
        return (
            <Card
                sx={{
                    height: "100%",
                    backgroundColor: "#020617",
                    border: "1px solid #1e293b",
                }}
            >
                <CardContent>
                    <Typography>Loading AI insights...</Typography>
                </CardContent>
            </Card>
        );
    }

    if (!logId) {
        return (
            <Card
                sx={{
                    height: "100%",
                    backgroundColor: "#020617",
                    border: "1px solid #1e293b",
                }}
            >
                <CardContent>
                    <Typography variant="h6">AI Insights</Typography>
                    <Divider sx={{ my: 1 }} />
                    <Typography variant="body2">
                        Select a log entry to view AI insights.
                    </Typography>
                </CardContent>
            </Card>
        );
    }

    if (!log) {
        return (
            <Card
                sx={{
                    height: "100%",
                    backgroundColor: "#020617",
                    border: "1px solid #1e293b",
                }}
            >
                <CardContent>
                    <Typography variant="h6">AI Insights</Typography>
                    <Divider sx={{ my: 1 }} />
                    <Typography variant="body2">Unable to load log details.</Typography>
                </CardContent>
            </Card>
        );
    }

    /* ------------------ Enrichment selection ------------------ */
    const camel = parseGpt(log?.ai_analysis?.gptEnrichment);
    const snake = parseGpt(log?.ai_analysis?.gpt_enrichment);
    const usingMock = !camel && !snake;
    const enrichment = camel || snake || buildSmartMock(log);

    /* ------------------ Context fields ------------------ */
    const severityRaw = log?.ai_analysis?.severity ?? "UNKNOWN";
    const severity = String(severityRaw).toUpperCase();
    const category = log?.ai_analysis?.category ?? null;
    const workstation = log?.workstation ?? null;
    const logTime = log?.log_datetime ?? null;

    const isCritical = severity === "CRITICAL";

    /* ------------------ Chip styles (professional palette) ------------------ */
    const severityChipSx = {
        fontWeight: 800,
        borderRadius: "8px",
        bgcolor:
            severity === "CRITICAL"
                ? "rgba(239, 68, 68, 0.16)"
                : severity === "ERROR"
                    ? "rgba(220, 38, 38, 0.14)"
                    : severity === "HIGH"
                        ? "rgba(249, 115, 22, 0.14)"
                        : severity === "WARNING"
                            ? "rgba(234, 179, 8, 0.14)"
                            : "rgba(56, 189, 248, 0.12)",
        color:
            severity === "CRITICAL"
                ? "#fecaca"
                : severity === "ERROR"
                    ? "#fca5a5"
                    : severity === "HIGH"
                        ? "#fed7aa"
                        : severity === "WARNING"
                            ? "#fde68a"
                            : "#bae6fd",
        border: "1px solid",
        borderColor:
            severity === "CRITICAL"
                ? "#ef4444"
                : severity === "ERROR"
                    ? "#dc2626"
                    : severity === "HIGH"
                        ? "#f97316"
                        : severity === "WARNING"
                            ? "#eab308"
                            : "#38bdf8",
    } as const;

    const categoryChipSx = {
        borderRadius: "8px",
        bgcolor: "rgba(99, 102, 241, 0.16)",
        color: "#c7d2fe",
        border: "1px solid #6366f1",
        fontWeight: 600,
    } as const;

    const workstationChipSx = {
        borderRadius: "8px",
        bgcolor: "rgba(20, 184, 166, 0.14)",
        color: "#99f6e4",
        border: "1px solid #14b8a6",
        fontWeight: 600,
    } as const;

    const timeChipSx = {
        borderRadius: "8px",
        bgcolor: "rgba(56, 189, 248, 0.12)",
        color: "#bae6fd",
        border: "1px solid #0ea5e9",
        fontFamily: "monospace",
        fontWeight: 600,
    } as const;

    return (
        <Card
            sx={{
                height: "100%",
                overflowY: "auto",
                backgroundColor: "#020617",
                border: "1px solid #1e293b",
                position: "relative",
                pl: isCritical ? "10px" : 0, // reserve space for indicator
            }}
        >
            {/* CRITICAL glowing indicator */}
            {isCritical && (
                <Box
                    sx={{
                        position: "absolute",
                        left: 0,
                        top: 0,
                        bottom: 0,
                        width: 6,
                        backgroundColor: "#ef4444",
                        animation: `${criticalGlow} 1.7s ease-in-out infinite`,
                        zIndex: 0,
                    }}
                />
            )}

            {/* Header */}

            <Box
                sx={{
                    px: 2,
                    py: 1,
                    borderBottom: "1px solid #1e293b",
                }}
            >

                <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>
                    AI Insights
                </Typography>
                {usingMock && (
                    <Typography variant="caption" sx={{ color: "#94a3b8" }}>
                        {hintText}
                    </Typography>
                )}
            </Box>

            {/* Content */}
            <CardContent sx={{ position: "relative", zIndex: 1 }}>
                {/* Context chips in different colors */}

                <Box
                    sx={{
                        display: "flex",
                        gap: 1,
                        flexWrap: "wrap",
                        mb: 2,
                    }}
                >


                    <Chip size="small" label={`Severity: ${severity}`} sx={severityChipSx} />

                    {category && (
                        <Chip
                            size="small"
                            label={`Category: ${category}`}
                            sx={categoryChipSx}
                        />
                    )}

                    {workstation && (
                        <Chip
                            size="small"
                            label={`Workstation: ${workstation}`}
                            sx={workstationChipSx}
                        />
                    )}

                    {logTime && (
                        <Chip size="small" label={`Time: ${logTime}`} sx={timeChipSx} />
                    )}
                </Box>

                {/* Summary */}
                <Typography variant="subtitle2" gutterBottom>
                    Summary
                </Typography>
                <Typography variant="body2" sx={{ whiteSpace: "pre-wrap", color: "#e2e8f0" }}>
                    {enrichment.summary ?? "No summary available."}
                </Typography>

                <Divider sx={{ my: 1 }} />

                {/* Root Cause */}
                <Typography variant="subtitle2" gutterBottom>
                    Root Cause
                </Typography>
                <Typography variant="body2"  sx={{ whiteSpace: "pre-wrap", color: "#e2e8f0" }}>
                    {enrichment.root_cause ?? "No root cause available."}
                </Typography>

                <Divider sx={{ my: 1 }} />


                {/* Recommendations */}
                <Typography variant="subtitle2" gutterBottom>
                    Recommended Actions
                </Typography>

                {enrichment.recommended_actions?.length ? (
                    <List dense>
                        {enrichment.recommended_actions.map((a, i) => (
                            <ListItem key={i} sx={{ pl: 0, color: "#e2e8f0" }}>
                                � {a}
                            </ListItem>
                        ))}
                    </List>
                ) : (
                    <Typography variant="body2" sx={{ color: "#e2e8f0" }}>
                        No recommendations available.
                    </Typography>
                )}
            </CardContent>
        </Card>
    );
}
