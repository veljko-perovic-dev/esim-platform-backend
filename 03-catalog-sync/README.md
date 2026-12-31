# Catalog sync

The provider owns the catalog. Every five minutes we copy it: prices change, packages disappear, and some of them come back.

- **Download first, then open the transaction.** If one page fails, [the sync](CatalogSyncService.cs) stops and the current catalog stays. Otherwise a part of the shop would disappear.
- **Packages are hidden, not deleted,** because old orders still need them. [One filter](ModelBuilderExtensions.cs) keeps them out of all normal queries.
- **Some come back.** The sync has to [look for hidden rows too](CatalogSyncService.Packages.cs), or it tries to insert the same package again and fails.
- **Migrations are written by hand** with FluentMigrator. I want to see exactly what will happen to the database before it happens.
