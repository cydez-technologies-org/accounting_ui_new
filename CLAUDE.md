# CLAUDE.md

## EF Core migrations are required for every model/entity change

This repo's DEV pipeline (`.github/workflows/deploy.yml`, `deploy-dev` job) runs a
`Check for pending model changes` gate before building:

```
dotnet ef migrations has-pending-model-changes --project BillingManagementSystem.Infrastructure --startup-project BillingManagementSystem.Api
```

This fails the pipeline if the EF Core model (entities under
`accounting_backend/BillingManagementSystem.Domain/Models/`,
`ApplicationDbContext`, etc.) has changed since the last migration.

**Before pushing any change to an entity/model class, you must generate a
matching migration:**

```
cd accounting_backend
export PATH="$PATH:$HOME/.dotnet/tools"
dotnet ef migrations add <DescriptiveName> --project BillingManagementSystem.Infrastructure --startup-project BillingManagementSystem.Api
```

Note: `BillingManagementSystem.Infrastructure/Migrations/` is gitignored in
this repo — migrations are not committed to git. Each environment (DEV, UAT,
PROD) maintains its own independent `Migrations/` folder directly on its
server, generated and applied on that box. If you add a migration locally,
you still need it applied to each target environment's database directly
(`dotnet ef database update`) — pushing the model change to `main` alone does
not apply any schema change anywhere.

Skipping this step causes real production incidents: entity properties that
exist in code but not in the database throw `SqlException: Invalid column
name '...'` (HTTP 500) on any endpoint that queries them, in all
environments that haven't had the matching migration applied.
