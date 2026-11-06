.PHONY: help setup db-up db-down db-logs db-ps db-shell compose-config

.DEFAULT_GOAL := help

help: ## Show available development commands
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | sort | awk 'BEGIN {FS = ":.*?## "}; {printf "%-18s %s\n", $$1, $$2}'

setup: ## Create a local .env from the example if one does not exist
	@test -f .env || cp .env.example .env
	@echo "Review .env and replace the local placeholder password before starting services."

compose-config: ## Validate the Docker Compose configuration
	docker compose config --quiet

db-up: ## Start PostgreSQL and wait for its health check
	docker compose up -d --wait

db-down: ## Stop local services (keeps the database volume)
	docker compose down

db-logs: ## Follow PostgreSQL logs
	docker compose logs -f db

db-ps: ## Show service status
	docker compose ps

db-shell: ## Open a psql session in the PostgreSQL container
	docker compose exec db psql -U "$${POSTGRES_USER:-app}" -d "$${POSTGRES_DB:-engineering_products}"
