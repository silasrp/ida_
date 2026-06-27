import {
    Box,
    TextField,
    Button,
    MenuItem,
    ToggleButton,
    ToggleButtonGroup,
    Autocomplete
} from "@mui/material";
import { useState, useEffect } from "react";
import type { LogFilters } from "../models/LogFilters";
import { getWorkstations } from "../api/dashboardApi";

type TimeRange = "1h" | "24h" | "7d" | "30d";

interface Props {
    onChange: (filters: LogFilters) => void;
}

export default function Filters({ onChange }: Props) {

    const [workstation, setWorkstation] = useState<string | null>(null);
    const [workstationOptions, setWorkstationOptions] = useState<string[]>([]);

    const [severity, setSeverity] = useState("");
    const [search, setSearch] = useState("");
    const [timeRange, setTimeRange] = useState<TimeRange | null>(null);

    /* ? LOAD WORKSTATIONS */
    useEffect(() => {
        const load = async () => {
            try {
                const res = await getWorkstations();
                setWorkstationOptions(res.data || []);
            } catch (err) {
                console.error("Failed to load workstations", err);
            }
        };
        load();
    }, []);

    /* ? APPLY FILTERS */
    const applyFilters = () => {
        onChange({
            workstation: workstation || undefined,
            severity: severity || undefined,
            search: search || undefined,
            timeRange: timeRange ?? undefined
        });
    };

    /* ? RESET */
    const resetFilters = () => {
        setWorkstation(null);
        setSeverity("");
        setSearch("");
        setTimeRange(null);
        onChange({});
    };

    return (
        <Box
            sx={{
                width: "100%",
                p: 1,
                backgroundColor: "#020617",
                border: "1px solid #1e293b",
                borderRadius: 2,
                display: "flex",
                gap: 1,
                alignItems: "center",
                flexWrap: "nowrap",
            }}
        >

            {/* ? WORKSTATION AUTOCOMPLETE */}
            <Autocomplete
                size="small"
                options={workstationOptions}
                value={workstation}
                onChange={(_, value) => setWorkstation(value)}
                sx={{ flex: "0 0 200px" }}

                renderInput={(params) => (
                    <TextField
                        {...params}
                        label="Workstation"
                        variant="outlined"
                    />
                )}
            />

            {/* ? SEVERITY */}
            <TextField
                size="small"
                select
                label="Severity"
                value={severity}
                onChange={(e) => setSeverity(e.target.value)}
                sx={{ flex: "0 0 150px" }}
            >
                <MenuItem value="">All</MenuItem>
                <MenuItem value="INFO">Info</MenuItem>
                <MenuItem value="WARNING">Warning</MenuItem>
                <MenuItem value="CRITICAL">Critical</MenuItem>
                <MenuItem value="HIGH">High</MenuItem>
            </TextField>

            {/* ? SEARCH */}
            <TextField
                size="small"
                label="Search Logs"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                sx={{ flex: 1 }}
            />

            {/* ? TIME RANGE */}
            <ToggleButtonGroup
                value={timeRange}
                exclusive
                onChange={(_, value) => setTimeRange(value)}
                size="small"
                sx={{
                    height: 34,
                    borderRadius: 2,
                    border: "1px solid #1e293b",
                    overflow: "hidden",

                    "& .MuiToggleButton-root": {
                        border: "none",
                        color: "#94a3b8",
                        fontSize: 13,
                        px: 1.8,
                        textTransform: "none",
                    }
                }}
            >
                <ToggleButton value="1h">1H</ToggleButton>
                <ToggleButton value="24h">24H</ToggleButton>
                <ToggleButton value="7d">7D</ToggleButton>
                <ToggleButton value="30d">30D</ToggleButton>
            </ToggleButtonGroup>

            {/* ? ACTION BUTTONS */}
            <Box sx={{ display: "flex", gap: 1, flex: "0 0 200px" }}>
                <Button size="small" variant="contained" fullWidth onClick={applyFilters}>
                    Apply
                </Button>

                <Button size="small" variant="outlined" fullWidth onClick={resetFilters}>
                    Reset
                </Button>
            </Box>

        </Box>
    );
}