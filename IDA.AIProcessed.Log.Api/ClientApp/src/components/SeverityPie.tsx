import type { LogFilters } from "../models/LogFilters";
import { useEffect, useState, useCallback } from "react";
import {
    BarChart,
    Bar,
    XAxis,
    YAxis,
    Tooltip,
    ResponsiveContainer,
    CartesianGrid

} from "recharts";
import { getFilterByCategory, getFilterBySeverity, getWorkstations } from "../api/dashboardApi";
import { connection } from "../signalr";
import { Card, CardContent, Typography, Box } from "@mui/material";


const COLORS: Record<string, string> = {
    "Unhandled Application Log": "#ef4444",
    "Authentication / Authorization Failure": "#f97316",
    "Performance Issue": "#38bdf8",
    "Normal Operation Log": "#22c55e",
    // Severity colors
    "Critical": "#ef4444",
    "High": "#f97316",
    "Warning": "#facc15",
    "Info": "#22c55e"
};

// Aggregated per-workstation chart item with dynamic keys for categories/severities
type WorkstationChartItem = {
    workstation: string;
    // allow dynamic access like item["Critical"] or item["Normal Operation Log"]
    [key: string]: number | string | undefined;
};

interface SeverityPieProps {
    filters?: LogFilters;
    onWorkstationSelect?: (workstation: string) => void;
}

export default function SeverityBar({ filters, onWorkstationSelect }: SeverityPieProps) {
    const [data, setData] = useState<WorkstationChartItem[]>([]);
    const [chartType, setChartType] = useState<"category" | "severity">("category");
    const [severityData, setSeverityData] = useState<WorkstationChartItem[]>([]);

    /* ? LOAD SEVERITY DATA */
    const loadSeverityData = useCallback(async () => {
        try {
            console.log("Loading severity distribution...");

            const workstationFilter = filters?.workstation;

            // If workstation filter is set, only load that one
            const workstationsList = workstationFilter
                ? [workstationFilter]
                : (await getWorkstations()).data || [];

            console.log("Workstations list:", workstationsList);

            const groupedData: Record<string, any> = {};

            // For each workstation, get severity distribution
            for (const ws of workstationsList) {
                try {
                    const severityRes = await getFilterBySeverity({ workstation: ws, timeRange: filters?.timeRange });

                    console.log(`Severity for ${ws}:`, severityRes.data);

                    if (!groupedData[ws]) {
                        groupedData[ws] = { workstation: ws };
                    }

                    // Process severity data
                    severityRes.data?.forEach((item: any) => {
                        const severity = item.key?.charAt(0).toUpperCase() + item.key?.slice(1).toLowerCase() || "Info";
                        if (["Critical", "High", "Warning", "Info"].includes(severity)) {
                            groupedData[ws][severity] = item.count || 0;
                        }
                    });
                } catch (err) {
                    console.error(`Error loading severity for ${ws}:`, err);
                }
            }

            console.log("Final grouped data:", JSON.stringify(groupedData, null, 2));

            const chartData: WorkstationChartItem[] = Object.values(groupedData)
                .map((item: any) => ({
                    workstation: item.workstation,
                    "Critical": item["Critical"] || 0,
                    "High": item["High"] || 0,
                    "Warning": item["Warning"] || 0,
                    "Info": item["Info"] || 0
                }))
                .sort((a, b) => (b["Critical"] as number) - (a["Critical"] as number));

            console.log("Final severity chart data:", JSON.stringify(chartData, null, 2));
            setSeverityData(chartData);

        } catch (err) {
            console.error("Error loading severity chart", err);
        }
    }, [filters?.workstation, filters?.timeRange]);

    /* ? LOAD DATA WITH FILTER */
    const load = useCallback(async () => {
        try {
            console.log("Loading workstations and aggregated data...");

            // If workstation filter is set, only load that one
            const workstationFilter = filters?.workstation;
            const workstationsList = workstationFilter
                ? [workstationFilter]
                : (await getWorkstations()).data || [];

            console.log("Workstations:", workstationsList);

            const groupedData: Record<string, any> = {};

            // For each workstation, get the category distribution
            for (const ws of workstationsList) {
                try {
                    const categoryRes = await getFilterByCategory({ workstation: ws, timeRange: filters?.timeRange });

                    console.log(`Categories for ${ws}:`, categoryRes.data);

                    if (!groupedData[ws]) {
                        groupedData[ws] = { workstation: ws };
                    }

                    // Process category data
                    categoryRes.data?.forEach((item: any) => {
                        const category = item.key?.toLowerCase();
                        let categoryName = "";


                        if (category?.includes("unhandled")) {
                            categoryName = "Unhandled Application Log";
                        } else if (category?.includes("authentication")) {
                            categoryName = "Authentication / Authorization Failure";
                        } else if (category?.includes("performance")) {
                            categoryName = "Performance Issue";
                        } else if (category?.includes("normal")) {
                            categoryName = "Normal Operation Log";
                        }


                        if (categoryName) {
                            groupedData[ws][categoryName] = item.count || 0;
                        }
                    });
                } catch (err) {
                    console.error(`Error loading categories for ${ws}:`, err);
                }
            }

            console.log("Total grouped data:", groupedData);

            // Convert to array and ensure all categories exist
            const chartData: WorkstationChartItem[] = Object.values(groupedData)
                .map((item: any) => ({
                    ...item,
                    "Unhandled Application Log": item["Unhandled Application Log"] || 0,
                    "Authentication / Authorization Failure": item["Authentication / Authorization Failure"] || 0,
                    "Performance Issue": item["Performance Issue"] || 0,
                    "Normal Operation Log": item["Normal Operation Log"] || 0
                }))
                .sort((a, b) => (b["Critical"] as number) - (a["Critical"] as number));

            console.log("Final aggregated chart data:", JSON.stringify(chartData, null, 2));
            setData(chartData);

        } catch (err) {
            console.error("Error loading chart", err);
        }
    }, [filters?.workstation, filters?.timeRange]);

    /* ? INITIAL + FILTER CHANGE */
    useEffect(() => {
        load();
        loadSeverityData();
    }, [load, loadSeverityData]);

    /* ? SIGNALR */
    useEffect(() => {

        const handler = (newLog: any) => {

            const category = newLog?.ai_analysis?.category?.toLowerCase();
            const workstationName = newLog?.workstation || "Unknown";

            if (!category) return;

            let categoryName = "";

            if (category.includes("unhandled")) {
                categoryName = "Unhandled Application Log";
            } else if (category.includes("authentication")) {
                categoryName = "Authentication / Authorization Failure";
            } else if (category.includes("performance")) {
                categoryName = "Performance Issue";
            } else if (category.includes("normal")) {
                categoryName = "Normal Operation Log";
            }

            if (!categoryName) return;

            setData((prev) => {
                const updated = [...prev];
                const wsIndex = updated.findIndex(item => item.workstation === workstationName);

                if (wsIndex >= 0) {
                    updated[wsIndex] = {
                        ...updated[wsIndex],
                        [categoryName]: (Number(updated[wsIndex][categoryName]) || 0) + 1
                    };
                } else {
                    // Add new workstation if it doesn't exist
                    const newWsData: WorkstationChartItem = {
                        workstation: workstationName,
                        "Unhandled Application Log": 0,
                        "Authentication / Authorization Failure": 0,
                        "Performance Issue": 0,
                        "Normal Operation Log": 0
                    };
                    newWsData[categoryName] = 1;
                    updated.push(newWsData);
                }

                return updated;
            });
        };

        connection.on("NewLog", handler);

    }, []);

    return (
        <Card
            sx={{
                height: 270,
                borderRadius: 2,
                border: "1px solid #1e293b",
                backgroundColor: "#020617"
            }}
        >
            <CardContent sx={{ p: 1.5 }}>

                {/* ? HEADER WITH TOGGLE */}
                <Box
                    sx={{
                        display: "flex",
                        justifyContent: "space-between",
                        alignItems: "center",
                        mb: 1
                    }}
                >
                    <Box sx={{ display: "flex", gap: 1 }}>
                        <Box
                            onClick={() => setChartType("category")}
                            sx={{
                                px: 2,
                                py: 0.5,
                                borderRadius: 1,
                                cursor: "pointer",
                                backgroundColor: chartType === "category" ? "rgba(56, 189, 248, 0.2)" : "transparent",
                                border: chartType === "category" ? "1px solid #38bdf8" : "1px solid #334155",
                                color: chartType === "category" ? "#38bdf8" : "#94a3b8",
                                fontSize: 12,
                                fontWeight: 600,
                                transition: "all 0.2s",
                                "&:hover": {
                                    borderColor: "#38bdf8",
                                    color: "#38bdf8"
                                }
                            }}
                        >
                            Category Distribution
                        </Box>
                        <Box
                            onClick={() => setChartType("severity")}
                            sx={{
                                px: 2,
                                py: 0.5,
                                borderRadius: 1,
                                cursor: "pointer",
                                backgroundColor: chartType === "severity" ? "rgba(56, 189, 248, 0.2)" : "transparent",
                                border: chartType === "severity" ? "1px solid #38bdf8" : "1px solid #334155",
                                color: chartType === "severity" ? "#38bdf8" : "#94a3b8",
                                fontSize: 12,
                                fontWeight: 600,
                                transition: "all 0.2s",
                                "&:hover": {
                                    borderColor: "#38bdf8",
                                    color: "#38bdf8"
                                }
                            }}
                        >
                            Severity Distribution
                        </Box>
                    </Box>
                </Box>

                <Box sx={{ display: "flex", gap: 1.5, alignItems: "flex-start" }}>
                    {/* LEFT: CHART */}
                    <Box sx={{
                        flex: 1,
                        minWidth: 0,
                        height: 350,
                        cursor: !filters?.workstation ? 'pointer' : 'default'
                    }}>
                        <ResponsiveContainer width="100%" height="100%">
                            <BarChart
                                data={chartType === "category" ? data : severityData}
                                margin={{ top: 20, right: 30, left: 30, bottom: 80 }}
                                onClick={(state: any) => {
                                    if (state && state.activeTooltipIndex !== undefined) {
                                        const chartData = chartType === "category" ? data : severityData;
                                        const clickedItem = chartData[state.activeTooltipIndex];
                                        if (clickedItem && clickedItem.workstation && !filters?.workstation) {
                                            onWorkstationSelect?.(clickedItem.workstation);
                                        }
                                    }
                                }}
                            >
                                <CartesianGrid stroke="#1e293b" strokeDasharray="3 3" />

                                <XAxis
                                    dataKey="workstation"
                                    type="category"
                                    stroke="#94a3b8"
                                    tick={{ fill: "#e2e8f0", fontSize: 10 }}
                                    angle={-45}
                                    textAnchor="end"
                                    height={100}
                                />

                                <YAxis
                                    type="number"
                                    stroke="#94a3b8"
                                    tick={{ fill: "#e2e8f0", fontSize: 11 }}
                                />

                                <Tooltip
                                    formatter={(value: any) => `${Number(value)}`}
                                    cursor={{ fill: "rgba(148,163,184,0.1)" }}
                                    contentStyle={{
                                        backgroundColor: "#020617",
                                        border: "1px solid #334155",
                                        borderRadius: 6,
                                        padding: "8px",
                                        fontSize: "12px",
                                        color: "#e2e8f0",
                                    }}
                                />

                                {chartType === "category" ? (
                                    <>
                                        <Bar dataKey="Unhandled Application Log" fill={COLORS["Unhandled Application Log"]} isAnimationActive={false} />
                                        <Bar dataKey="Authentication / Authorization Failure" fill={COLORS["Authentication / Authorization Failure"]} isAnimationActive={false} />
                                        <Bar dataKey="Performance Issue" fill={COLORS["Performance Issue"]} isAnimationActive={false} />
                                        <Bar dataKey="Normal Operation Log" fill={COLORS["Normal Operation Log"]} isAnimationActive={false} />
                                    </>
                                ) : (
                                    <>
                                        <Bar dataKey="Critical" fill={COLORS["Critical"]} isAnimationActive={false} />
                                        <Bar dataKey="High" fill={COLORS["High"]} isAnimationActive={false} />
                                        <Bar dataKey="Warning" fill={COLORS["Warning"]} isAnimationActive={false} />
                                        <Bar dataKey="Info" fill={COLORS["Info"]} isAnimationActive={false} />
                                    </>
                                )}
                            </BarChart>
                        </ResponsiveContainer>
                    </Box>

                    {/* RIGHT: LEGEND */}
                    <Box sx={{ display: "flex", flexDirection: "column", gap: 1, minWidth: 180, pt: 2 }}>
                        {chartType === "category" ? (
                            Object.entries(COLORS).slice(0, 4).map(([category, color]) => (
                                <Box key={category} sx={{ display: "flex", alignItems: "center", gap: 0.75 }}>
                                    <Box sx={{ width: 12, height: 12, backgroundColor: color, borderRadius: 0.5, flexShrink: 0 }} />
                                    <Typography sx={{ fontSize: 11, color: "#e2e8f0", whiteSpace: "nowrap" }}>
                                        {category}
                                    </Typography>
                                </Box>
                            ))
                        ) : (
                            ["Critical", "High", "Warning", "Info"].map((severity) => (
                                <Box key={severity} sx={{ display: "flex", alignItems: "center", gap: 0.75 }}>
                                    <Box sx={{ width: 12, height: 12, backgroundColor: COLORS[severity], borderRadius: 0.5, flexShrink: 0 }} />
                                    <Typography sx={{ fontSize: 11, color: "#e2e8f0", whiteSpace: "nowrap" }}>
                                        {severity}
                                    </Typography>
                                </Box>
                            ))
                        )}
                    </Box>
                </Box>
            </CardContent>
        </Card>
    );
}