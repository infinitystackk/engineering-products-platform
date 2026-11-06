.PHONY: help setup db-up db-down db-logs db-ps db-shell compose-config api-test db-migrate demo-up demo-down demo-logs demo-ps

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

api-test: ## Run API automated tests (requires .NET 10 SDK)
	dotnet test services/api/EngineeringProducts.Api.Tests/EngineeringProducts.Api.Tests.csproj

db-migrate: ## Apply EF Core migrations (export ConnectionStrings__Postgres first)
	dotnet tool restore
	dotnet ef database update --project services/api/EngineeringProducts.Api/EngineeringProducts.Api.csproj

DEMO_COMPOSE = docker compose --profile demo -f docker-compose.yml -f docker-compose.demo.yml

demo-up: ## Start the integrated API, Product Factory seed, PostgreSQL, and storefront demo
	$(DEMO_COMPOSE) up --build -d
	@echo "Storefront: http://localhost:3000"
	@echo "API:        http://localhost:8080"

demo-down: ## Stop the demo stack while preserving the PostgreSQL volume
	$(DEMO_COMPOSE) down

demo-logs: ## Follow logs from all demo services
	$(DEMO_COMPOSE) logs -f

demo-ps: ## Show demo service status
	$(DEMO_COMPOSE) ps
