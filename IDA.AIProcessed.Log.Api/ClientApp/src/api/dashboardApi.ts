import axios from "axios";


//const API_BASE = import.meta.env.PROD
//    ? ""                     // ? same origin in production
//    : "http://localhost:7117/api/dashboard";


//     const api = axios.create({

//         baseURL: API_BASE, //"https://localhost:7117/api/dashboard",

//         });

/**
 * VITE_API_BASE_URL:
 * - Development: "http://localhost:5207"
 * - Production (wwwroot same-origin): "" (empty)
 */
const ORIGIN = import.meta.env.PROD
    ? ""                     // ? same origin in production
    : "http://localhost:7117";

// If production and ORIGIN is empty => same-origin (relative URLs)
const BASE_ORIGIN = import.meta.env.PROD && ORIGIN === "" ? "" : ORIGIN;

// Your controller route prefix
const API_BASE = `${BASE_ORIGIN}/api/dashboard`;

const api = axios.create({
    baseURL: API_BASE,
});

export const getFilterByCategory = (params?: any) =>
    api.get("/filtercategory", { params });

export const getFilterBySeverity = (params?: any) =>
    api.get("/filterseverity", { params });

export const getKpis = (params?: any) => api.get("/kpis", { params });

export const getActivity = (params?: any) =>
    api.get("/activity", { params });

export const getLogs = (params: any) => api.get("/logs", { params });

export const getWorkstations = () =>
    api.get("/workstations");



export const getLogById = (id: string) =>
    api.get(`/log`, {
        params: { id }
    });


export default api; 