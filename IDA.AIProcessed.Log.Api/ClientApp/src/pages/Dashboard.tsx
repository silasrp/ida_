import { useState } from "react";
import { Box, Typography } from "@mui/material";
import Filters from "../components/Filters";
import Kpis from "../components/Kpis";
import SeverityPie from "../components/SeverityPie";
import LogTable from "../components/LogTable";
import AIInsights from "../components/AIInsights";
import type { LogFilters } from "../models/LogFilters";

export default function Dashboard() {
    const [filters, setFilters] = useState<LogFilters>({});
    const [selectedLogId, setSelectedLogId] = useState<string | null>(null);

    const handleWorkstationSelect = (workstation: string) => {
        setFilters(prev => ({
            ...prev,
            workstation: workstation
        }));
    };

    return (
        <Box
            sx={{
                width: "100%",
                height: "100%",
                display: "flex",
                flexDirection: "column",
                overflow: "hidden",
                backgroundColor: "#020617",
            }}
        >
            {/* =========================
    ? COMPACT HEADER
========================= */}
            <Box
                sx={{
                    px: 2,
                    py: 0.8,              // ? reduced height
                    mb: 1,                // ? less gap
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "space-between",
                    borderBottom: "1px solid #1e293b",
                }}
            >
                {/* LEFT: TITLE */}
                <Box>
                    <Typography
                        variant="subtitle1"   // ? smaller than h6
                        sx={{
                            fontWeight: 700,
                            background: "linear-gradient(90deg, #38bdf8, #6366f1)",
                            WebkitBackgroundClip: "text",
                            WebkitTextFillColor: "transparent",
                            letterSpacing: 0.4,
                            lineHeight: 1.2,
                        }}
                    >
                        IDA Dashboard
                    </Typography>

                    <Typography
                        variant="caption"
                        sx={{
                            color: "#94a3b8",
                            fontSize: 11,     // ? smaller subtitle
                        }}
                    >
                        Real-time monitoring & AI insights
                    </Typography>
                </Box>

                {/* RIGHT: STATUS */}
                <Box
                    sx={{
                        px: 1.2,
                        py: 0.3,
                        borderRadius: 1,
                        backgroundColor: "rgba(34,197,94,0.1)",
                        border: "1px solid #22c55e",
                        color: "#86efac",
                        fontSize: 11,      // ? reduced text
                        fontWeight: 600,
                    }}
                >
                    LIVE
                </Box>
            </Box>


            {/* =========================
          ? FILTER BAR
      ========================= */}
            <Box sx={{ flexShrink: 0, pb: 1, px: 1 }}>
                <Filters onChange={setFilters} />
            </Box>

            {/* =========================
          ? KPI ROW
      ========================= */}
            <Box sx={{ flexShrink: 0, pb: 1, px: 1 }}>
                <Kpis filters={filters} />
            </Box>

            {/* =========================
          ? CHARTS ROW
      ========================= */}
            <Box
                sx={{
                    display: "flex",
                    gap: 2,
                    flexShrink: 0,
                    pb: 1,
                    px: 1,
                }}
            >
                <Box sx={{ flex: 1 }}>
                    <SeverityPie filters={filters} onWorkstationSelect={handleWorkstationSelect} />
                </Box>
            </Box>

            {/* =========================
          ? MAIN CONTENT ROW
      ========================= */}
            <Box
                sx={{
                    display: "flex",
                    flex: 1,
                    gap: 2,
                    minHeight: 0,
                    px: 1,
                    pb: 1,
                }}
            >
                {/* LEFT: LOG TABLE */}
                <Box
                    sx={{
                        flex: 2,
                        minWidth: 0,
                        minHeight: 0,
                    }}
                >
                    <LogTable
                        filters={filters}
                        onSelectLogId={setSelectedLogId}
                    />
                </Box>

                {/* RIGHT: AI INSIGHTS */}
                <Box
                    sx={{
                        flex: 1,
                        minWidth: 0,
                        minHeight: 0,
                    }}
                >
                    <AIInsights logId={selectedLogId} />
                </Box>
            </Box>
        </Box>
    );
}