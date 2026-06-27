import { useEffect, useState } from "react";
import {
    BarChart,
    Bar,
    XAxis,
    YAxis,
    Tooltip,
    ResponsiveContainer
} from "recharts";
import { getActivity } from "../api/dashboardApi";
import { connection } from "../signalr";
import {
    Card,
    CardContent,
    Typography,
    Box,
    TextField,
    MenuItem
} from "@mui/material";

/* ? SEVERITY OPTIONS */
const severityOptions = [
    { label: "All", value: "" },
    { label: "Info", value: "INFO" },
    { label: "Warning", value: "WARNING" },
    { label: "High", value: "HIGH" },
    { label: "Critical", value: "CRITICAL" }
];

export default function LogActivityChart() {

    const [data, setData] = useState<any[]>([]);

    /* ? LOCAL STATE (chart-specific filter) */
    const [severity, setSeverity] = useState("");

    /* ? LOAD FUNCTION */
    const load = async () => {
        try {
            const res = await getActivity({
                severity: severity || undefined   // ? apply filter
            });

            setData(res.data);
        } catch (err) {
            console.error("Activity load failed", err);
        }
    };

    /* ? LOAD ON INIT + CHANGE */
    useEffect(() => {
        load();
    }, [severity]);

    /* ? SIGNALR LIVE UPDATE */
    useEffect(() => {

        const handler = (newLog: any) => {

            //console.log("? ACTIVITY LIVE:", newLog);

            const ws = newLog?.workstation;
            const logSeverity = newLog?.ai_analysis?.severity?.toUpperCase();

            if (!ws) return;

            // ? Apply severity filter
            if (severity && logSeverity !== severity) return;

            setData((prev) => {

                const updated = [...prev];

                // ? find existing workstation
                const index = updated.findIndex(x => x.workstation === ws);

                if (index >= 0) {
                    updated[index] = {
                        ...updated[index],
                        count: updated[index].count + 1   // ? increment
                    };
                } else {
                    // ? new workstation entry
                    updated.unshift({
                        workstation: ws,
                        count: 1
                    });
                }

                return updated.slice(0, 10); // ? keep top 10
            });
        };

        connection.on("NewLog", handler);

        //return () => {
        //    connection.off("NewLog", handler);
        //};

    }, [severity]);

    return (
        <Card
            sx={{
                height: 200,
                borderRadius: 2,
                border: "1px solid #1e293b",
                backgroundColor: "#020617",
            }}
        >
            <CardContent sx={{ p: 1.5 }}>

                {/* ? HEADER WITH DROPDOWN */}
                <Box
                    sx={{
                        display: "flex",
                        justifyContent: "space-between",
                        alignItems: "center",
                        mb: 1,
                    }}
                >
                    <Typography
                        variant="subtitle2"
                        sx={{
                            fontWeight: 700,
                            color: "#e2e8f0",
                            fontSize: 13,
                        }}
                    >
                        Workstation Activity
                    </Typography>

                    {/* ? SEVERITY DROPDOWN */}
                    <TextField
                        select
                        size="small"
                        label="Severity"
                        value={severity ?? ""}   // ? ensures default = All
                        onChange={(e) => setSeverity(e.target.value)}
                        sx={{ width: 120 }}
                    >
                        {severityOptions.map((opt) => (
                            <MenuItem key={opt.value} value={opt.value}>
                                {opt.label}
                            </MenuItem>
                        ))}
                    </TextField>
                </Box>

                {/* ? CHART */}
                <ResponsiveContainer width="100%" height={140}>
                    <BarChart data={data}>

                        <XAxis
                            dataKey="workstation"
                            stroke="#94a3b8"
                            tick={{
                                fontSize: 11,
                                fill: "#e2e8f0",
                                fontWeight: 600,
                            }}

                            /* ? PROFESSIONAL LABEL */
                            label={{
                                value: "Workstation",
                                position: "insideBottom",
                                offset: -2,
                                style: {
                                    fill: "#94a3b8",
                                    fontSize: 12,
                                }
                            }}
                        />


                        <YAxis
                            stroke="#64748b"
                            tick={{
                                fontSize: 10,
                                fill: "#cbd5f5",
                            }}

                            /* ? PROFESSIONAL LABEL */
                            label={{
                                value: "Log Count",
                                angle: -90,
                                position: "insideLeft",
                                style: {
                                    fill: "#94a3b8",
                                    fontSize: 12,
                                }
                            }}
                        />

                        <Tooltip
                            contentStyle={{
                                backgroundColor: "#020617",
                                border: "1px solid #1e293b",
                                fontSize: "12px",
                            }}
                        />

                        <Bar
                            dataKey="count"
                            fill="#38bdf8"
                            radius={[4, 4, 0, 0]}
                        />

                    </BarChart>
                </ResponsiveContainer>

            </CardContent>
        </Card>
    );
}