\set ON_ERROR_STOP on

-- Run once as the PostgreSQL administrator connected to the marketplace database.
-- Set the two passwords interactively with psql's \password after this script.
BEGIN;
CREATE ROLE marketplace_migrator LOGIN;
CREATE ROLE marketplace_api LOGIN;

REVOKE CONNECT, TEMPORARY ON DATABASE marketplace FROM PUBLIC;
GRANT CONNECT ON DATABASE marketplace TO marketplace_migrator, marketplace_api;
GRANT marketplace_migrator TO CURRENT_USER;
GRANT CREATE ON SCHEMA public TO marketplace_migrator;

CREATE SCHEMA catalogue AUTHORIZATION marketplace_migrator;
CREATE SCHEMA commerce AUTHORIZATION marketplace_migrator;
CREATE SCHEMA platform_identity AUTHORIZATION marketplace_migrator;
CREATE SCHEMA platform_workspace AUTHORIZATION marketplace_migrator;
CREATE SCHEMA product_factory AUTHORIZATION marketplace_migrator;
CREATE SCHEMA product_registry AUTHORIZATION marketplace_migrator;

GRANT USAGE ON SCHEMA catalogue, commerce, platform_identity, platform_workspace,
  product_factory, product_registry TO marketplace_api;
ALTER DEFAULT PRIVILEGES FOR ROLE marketplace_migrator IN SCHEMA
  catalogue, commerce, platform_identity, platform_workspace, product_factory, product_registry
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO marketplace_api;
ALTER DEFAULT PRIVILEGES FOR ROLE marketplace_migrator IN SCHEMA
  catalogue, commerce, platform_identity, platform_workspace, product_factory, product_registry
  GRANT USAGE, SELECT ON SEQUENCES TO marketplace_api;
REVOKE marketplace_migrator FROM CURRENT_USER;
COMMIT;
