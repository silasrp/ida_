import * as signalR from "@microsoft/signalr";
console.log("PROD:", import.meta.env.PROD);

const SIGNAL_BASE = import.meta.env.PROD
    ? ""                     // ? same origin in production
    : "http://localhost:7117";



export const connection = new signalR.HubConnectionBuilder()

    .withUrl(`${SIGNAL_BASE}/hubs/logs`)

    .withAutomaticReconnect()

    .build(); 