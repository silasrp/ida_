import { useEffect, useState, useCallback } from "react";
import { Card, CardContent, Typography, Box } from "@mui/material";
import { getKpis } from "../api/dashboardApi";
import { connection } from "../signalr";
import type { LogFilters } from "../models/LogFilters";

type KpiResponse = {
    total: number;
    critical: number;
    high: number;
    warnings: number;
    info: number;
};

type KpiItem = {
    key: keyof KpiResponse;
    label: string;
    accent: string;
    chipBg: string;
    valueColor: string;
};

interface KpisProps {
    filters?: LogFilters;
}

export default function Kpis({ filters }: KpisProps) {
    const [kpis, setKpis] = useState<KpiResponse | null>(null);

    const load = useCallback(async () => {
        try {
            console.log("Loading KPIs with workstation filter:", filters?.workstation, "timeRange:", filters?.timeRange);
            const res = await getKpis(filters?.workstation ? { workstation: filters.workstation, timeRange: filters.timeRange } : { timeRange: filters?.timeRange });
            console.log("KPI response:", res.data);
            setKpis(res.data);
        } catch (e) {
            console.error("Failed to load KPIs", e);
        }
    }, [filters?.workstation, filters?.timeRange]);

    useEffect(() => {
        load();
    }, [load]);

    useEffect(() => {
        const handler = (newLog: any) => {
            const severity = newLog?.ai_analysis?.severity?.toUpperCase();
            const logWorkstation = newLog?.workstation;

            if (!severity) return;

            // Only update KPIs if no workstation filter, or if the log matches the filtered workstation
            if (filters?.workstation && logWorkstation !== filters.workstation) {
                return;
            }

            setKpis((prev) => {
                if (!prev) return prev;

                const updated = { ...prev };

                if (severity === "INFO") updated.info += 1;
                else if (severity === "WARNING") updated.warnings += 1;
                else if (severity === "HIGH") updated.high += 1;
                else if (severity === "CRITICAL") updated.critical += 1;

                updated.total += 1;

                return updated;
            });
        };

        connection.on("NewLog", handler);

    }, [filters?.workstation]);


    if (!kpis) return null;

    const items: KpiItem[] = [
        { key: "critical", label: "Critical", accent: "#ef4444", chipBg: "rgba(239,68,68,0.10)", valueColor: "#fecaca" },
        { key: "high", label: "High", accent: "#f97316", chipBg: "rgba(249,115,22,0.10)", valueColor: "#fed7aa" },
        { key: "warnings", label: "Warnings", accent: "#facc15", chipBg: "rgba(250,204,21,0.10)", valueColor: "#fef9c3" },
        { key: "info", label: "Info", accent: "#22c55e", chipBg: "rgba(34,197,94,0.10)", valueColor: "#bbf7d0" },
        { key: "total", label: "Total Logs", accent: "#38bdf8", chipBg: "rgba(56,189,248,0.08)", valueColor: "#e2e8f0" },
    ];

    return (
        <Box
            sx={{
                width: "100%",
                display: "grid",
                gridTemplateColumns: {
                    xs: "1fr",
                    sm: "repeat(2, 1fr)",
                    md: "repeat(5, 1fr)",
                },
                gap: 1,
            }}
        >
            {items.map(item => {
                const value = kpis[item.key];

                return (
                    <Card
                        key={item.key}
                        sx={{
                            height: 74,              // ? compact height
                            borderRadius: 2,
                            border: "1px solid #1e293b",
                            backgroundColor: "#020617",
                            position: "relative",
                            overflow: "hidden",
                            transition: "all 120ms ease",
                            "&:hover": {
                                transform: "translateY(-1px)",
                                boxShadow: "0 8px 20px rgba(0,0,0,0.35)",
                            },
                        }}
                    >
                        {/* LEFT ACCENT STRIP */}
                        <Box
                            sx={{
                                position: "absolute",
                                left: 0,
                                top: 0,
                                bottom: 0,
                                width: 3,
                                backgroundColor: item.accent,
                            }}
                        />

                        {/* SUBTLE BACKGROUND */}
                        <Box
                            sx={{
                                position: "absolute",
                                inset: 0,
                                background: `linear-gradient(90deg, ${item.chipBg} 0%, transparent 60%)`,
                                pointerEvents: "none",
                            }}
                        />

                        <CardContent sx={{ p: 1, pl: 1.6 }}>

                            {/* LABEL ROW WITH DOT */}
                            <Box
                                sx={{
                                    display: "flex",
                                    alignItems: "center",
                                    gap: 0.6,
                                }}
                            >
                                {/* ? small dot replaces icon */}
                                <Box
                                    sx={{
                                        width: 6,
                                        height: 6,
                                        borderRadius: "50%",
                                        backgroundColor: item.accent,
                                    }}
                                />

                                <Typography
                                    variant="caption"
                                    sx={{
                                        color: "#94a3b8",
                                        fontSize: 10,
                                        textTransform: "uppercase",
                                        letterSpacing: 0.3,
                                    }}
                                >
                                    {item.label}
                                </Typography>
                            </Box>

                            {/* VALUE */}
                            <Typography
                                variant="subtitle1"
                                sx={{
                                    mt: 0.2,
                                    fontWeight: 800,
                                    color: item.valueColor,
                                    fontSize: 18,
                                }}
                            >
                                {value}
                            </Typography>

                        </CardContent>
                    </Card>
                );
            })}
        </Box>
    );
}