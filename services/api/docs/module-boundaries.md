# API module boundaries

The API remains a modular monolith. Catalogue and Product Registry have separate folders and persistence schemas, but are deployed as one process and share one EF Core context for now.

## Product Registry

Owns canonical product identity and immutable versioned release metadata:
- `Products/Domain/ProductRecord`: stable product slug and identity.
- `Products/Domain/ProductRelease`: version, manifest JSON, artifact SHA-256, lifecycle status, and publication timestamp.
- `Products/Contracts/ProductManifest`: package metadata contract, schema version 1.0.
- `Products/Contracts/ProductManifestValidator`: deterministic metadata validation.

A product slug is unique. A product version is unique per product. The database stores the manifest as PostgreSQL `jsonb`; artifact bytes are not stored in this database.

## Catalogue

Owns public listing metadata:
- `Catalogue/Domain/CatalogueListing`: product ID, category, summary, publication flag, and sort order.
- `Catalogue/Application/CatalogueQueryService`: read-only queries.
- `Catalogue/Api/CatalogueEndpoints`: HTTP transport endpoints.

Catalogue stores the Product Registry ID as a scalar identifier. It intentionally does not define an EF navigation relationship across module boundaries. Published catalogue responses include only published releases.

## Read-only HTTP API

- `GET /api/catalogue/products`
- `GET /api/catalogue/products?category=cloud-infrastructure`
- `GET /api/catalogue/products/{slug}`

No write, publishing, upload, payment, or download endpoint is exposed in this milestone. Empty catalogue results return an empty array; an unknown slug returns 404.

## Product manifest v1.0

The normative JSON Schema is [product-manifest-1.0.schema.json](../../../docs/contracts/product-manifest-1.0.schema.json).

The manifest carries schema version separately from product semantic version, a kebab-case product slug and category, display metadata, package format, a safe artifact file name, and a 64-character SHA-256 digest. Supported formats are `zip` and `tar.gz`.

The manifest describes artifact metadata only. It does not prove that an artifact exists, that its digest matches its bytes, or that it is safe to execute. Those checks belong to the future Product Factory and artifact-ingestion pipeline.

## Persistence and safety

The explicit EF migration creates the three tables and indexes. API startup does not apply migrations. Product release deletion is restricted while a product is referenced; catalogue ProductId is not a database foreign key, keeping module ownership separate. Review migration SQL before applying outside disposable/local environments.
