#!/bin/sh
set -e

(cd JellyJAV; dotnet build)
mkdir -p ./docker-config/plugins
docker-compose kill
docker-compose up -d