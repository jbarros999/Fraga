#!/bin/sh

echo "Aguardando Kibana..."

while true; do
  curl -s http://kibana:5601/api/status >/dev/null && break
  sleep 5
done

echo "Kibana disponível, criando Data View..."

curl -X POST "http://kibana:5601/api/data_views/data_view" \
  -H "kbn-xsrf: true" \
  -H "Content-Type: application/json" \
  -d '{
    "data_view": {
      "title": "financeprocessor-*",
      "name": "Finance Logs",
      "timeFieldName": "@timestamp"
    }
  }'

echo "Bootstrap do Kibana finalizado."
