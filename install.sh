#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v docker >/dev/null 2>&1; then
  echo "Install Docker first: https://docs.docker.com/engine/install/ubuntu/"
  exit 1
fi

if ! docker compose version >/dev/null 2>&1; then
  echo "Install Docker Compose plugin: sudo apt install docker-compose-v2"
  exit 1
fi

if [ ! -f .env ]; then
  cp .env.example .env
  echo "Created .env — edit passwords there, then run: ./install.sh"
  exit 1
fi

docker compose up -d --build
echo
echo "Dashboard: http://$(hostname -I 2>/dev/null | awk '{print $1}'):$(grep -E '^WEB_PORT=' .env | cut -d= -f2 || echo 8080)"
echo "On this machine: http://localhost:${WEB_PORT:-8080}"
