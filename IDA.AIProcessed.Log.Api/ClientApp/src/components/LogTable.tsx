import { useEffect, useState } from "react";
import {
    Box,
    Table,
    TableHead,
    TableRow,
    TableCell,
    TableBody,
    Button,
    Typography,
} from "@mui/material";
import { getLogs } from "../api/dashboardApi";
import { connection } from "../signalr";
import type { LogFilters } from "../models/LogFilters";

/* -------------------------------------------------
 * Helper: deduplicate logs by Elasticsearch _id
 * -------------------------------------------------*/
const dedupeById = (logs: any[]) => {
    const map = new Map<string, any>();
    logs.forEach((l) => {
        if (l?.id) map.set(l.id, l);
    });
    return Array.from(map.values());
};

interface Props {
    filters: LogFilters;
    onSelectLogId: (id: string) => void;
}

export default function LogTable({ filters, onSelectLogId }: Props) {
    const [logs, setLogs] = useState<any[]>([]);
    const [page, setPage] = useState(1);
    const pageSize = 10;

    /* Reset page on filter change */
    useEffect(() => {
        setPage(1);
    }, [filters]);

    /* Load logs */
    /* ? Load logs */
    useEffect(() => {
        const load = async () => {
            try {
                const res = await getLogs({ ...filters, page, pageSize });
                const data = dedupeById(res.data.data);

                setLogs(data);   // ? ONLY set logs here

            } catch (err) {
                console.error("Failed to load logs:", err);
            }
        };

        load();
    }, [filters, page]);

    /* ? ? ADD THIS EFFECT HERE */
    useEffect(() => {
        if (logs.length > 0) {
            onSelectLogId(logs[0].id);   // ? SAFE HERE
        }
    }, [logs]);

    /* ? SignalR updates */
    useEffect(() => {
        const handler = (log: any) => {
            if (!log?.id) return;
            if (page !== 1) return;

            setLogs((prev) => {
                return dedupeById([log, ...prev]).slice(0, pageSize);
            });
        };

        connection.on("NewLog", handler);
        //return () => connection.off("NewLog", handler);
    }, [page]);

    return (
        <Box
            sx={{
                height: "100%",
                display: "flex",
                flexDirection: "column",
                backgroundColor: "#020617",
                border: "1px solid #1e293b",
                borderRadius: 2,
                minHeight: 0,
            }}
        >
            {/* HEADER */}
            <Box
                sx={{
                    px: 2,
                    py: 0.8,
                    borderBottom: "1px solid #1e293b",
                    flexShrink: 0,
                }}
            >
                <Typography variant="subtitle1">Log Entries</Typography>
            </Box>

            {/* ? SCROLLABLE TABLE AREA */}
            <Box
                sx={{
                    flex: 1,                // ? fill remaining height
                    overflowY: "auto",      // ? vertical scrollbar
                    minHeight: 0,
                }}
            >
                <Table stickyHeader size="small">
                    <TableHead>
                        <TableRow>
                            <TableCell>Timestamp</TableCell>
                            <TableCell>Workstation</TableCell>
                            <TableCell>Severity</TableCell>
                            <TableCell>Message</TableCell>
                        </TableRow>
                    </TableHead>

                    <TableBody>
                        {logs.map((l) => (
                            <TableRow
                                key={l.id}
                                hover
                                sx={{ cursor: "pointer" }}
                                onClick={() => onSelectLogId(l.id)}
                            >
                                <TableCell>
                                    {new Date(l.log_datetime).toLocaleString()}
                                </TableCell>
                                <TableCell>{l.workstation}</TableCell>
                                <TableCell>{l.ai_analysis?.severity}</TableCell>
                                <TableCell>{l.message}</TableCell>
                            </TableRow>
                        ))}
                    </TableBody>
                </Table>
            </Box>

            {/* ? PAGINATION ALWAYS VISIBLE */}
            <Box
                sx={{
                    px: 1,
                    py: 0.8,
                    borderTop: "1px solid #1e293b",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    gap: 0.5,
                    flexShrink: 0,
                    flexWrap: "wrap",
                }}
            >
                {/* Previous 10 Pages Button */}
                <Button
                    size="small"
                    disabled={page <= 10}
                    onClick={() => setPage((p) => Math.max(1, p - 10))}
                    sx={{ fontSize: 11 }}
                >
                    ← Prev 10
                </Button>

                {/* Page Number Buttons */}
                {Array.from({ length: 10 }, (_, i) => {
                    const startPage = Math.floor((page - 1) / 10) * 10 + 1;
                    const pageNum = startPage + i;
                    return (
                        <Button
                            key={pageNum}
                            size="small"
                            variant={page === pageNum ? "contained" : "outlined"}
                            onClick={() => setPage(pageNum)}
                            sx={{
                                minWidth: 32,
                                width: 32,
                                height: 32,
                                padding: 0,
                                fontSize: 11,
                                ...(page === pageNum && {
                                    backgroundColor: "#38bdf8",
                                    borderColor: "#38bdf8",
                                    color: "#020617",
                                    fontWeight: 700,
                                }),
                                ...(page !== pageNum && {
                                    borderColor: "#1e293b",
                                    color: "#94a3b8",
                                    "&:hover": {
                                        borderColor: "#38bdf8",
                                        color: "#38bdf8",
                                    },
                                }),
                            }}
                        >
                            {pageNum}
                        </Button>
                    );
                })}

                {/* Next 10 Pages Button */}
                <Button
                    size="small"
                    onClick={() => setPage((p) => p + 10)}
                    sx={{ fontSize: 11 }}
                >
                    Next 10 →
                </Button>
            </Box>
        </Box>
    );
}
