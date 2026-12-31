using FluentMigrator;

namespace Project.Infrastructure.DbMigration.Migrations;

/// <summary>
/// Countries can be hidden. The slug has to be unique only among those that customers can see.
/// </summary>
[Migration(20251121124500, "Country soft delete and partial unique index")]
public class CountrySoftDelete : Migration
{
    public override void Up()
    {
        Alter.Table("ProviderCountries")
            .AddColumn("IsDeleted").AsBoolean().NotNullable().WithDefaultValue(false);

        Delete.Index("IX_ProviderCountries_Slug").OnTable("ProviderCountries");

        // A hidden country keeps its slug, and a country that customers see can still use the same one.
        Execute.Sql("""
            CREATE UNIQUE INDEX "IX_ProviderCountries_Slug"
            ON "ProviderCountries" ("Slug")
            WHERE "IsDeleted" = FALSE;
            """);
    }

    public override void Down()
    {
        Delete.Index("IX_ProviderCountries_Slug").OnTable("ProviderCountries");

        // The old index does not allow the same slug twice, so the hidden rows have to go first.
        Delete.FromTable("ProviderCountries").Row(new { IsDeleted = true });
        Delete.Column("IsDeleted").FromTable("ProviderCountries");

        Create.Index("IX_ProviderCountries_Slug").OnTable("ProviderCountries").OnColumn("Slug").Unique();
    }
}
