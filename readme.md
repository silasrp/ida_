# IDA-log-aggregator

End-to-end log aggregation + live dashboard:

**Windows (Filebeat) â†’ Logstash (Ingest) â†’ Kafka â†’ Logstash (Processing) â†’ Elasticsearch â†’ ASP.NET Core API + SignalR â†’ React Dashboard**

Configured for **CRD/CharlesRiver style application logs** (plaintext) like:

`yyyy-MM-dd HH:mm:ss,SSS [thread] LEVEL  Logger - Message -<optional uuid>`

â€¦and header lines like:

`===== machineName=VDI-0401,pid=17348,domainUser=CORP\kumar_d1,crdLogOnName=`

This build **attaches header fields to all subsequent log events** (keyed by host + log file path).

## Run infra
```bash
docker compose -f IDA-logAggregator-infra/docker-compose.yml up -d
```

## Configure Filebeat
Copy: `IDA-logAggregator-infra/filebeat/windows/filebeat.yml`
- Update `paths:`
- Update `output.logstash.hosts`

## Run API
Open `IDA-log-aggregator.sln` in VS2022 and run **IDA.LogAggregator.Api**.

## Run Dashboard
```bash
cd IDA-logAggregator-web/IDA-dashboard
npm install
npm run dev
```

