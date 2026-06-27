

export interface LogFilters {
    workstation?: string;
    severity?: string;
    search?: string;
    timeRange?: "1h" | "24h" | "7d" | "30d";
}
