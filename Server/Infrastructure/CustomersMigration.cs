using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Mavio.Flow.Infrastructure;

[DbContext(typeof(ProductDb))]
[Migration("202612160002_Customers")]
public sealed class CustomersMigration : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE customers (
            "Id" uuid PRIMARY KEY,
            "Email" varchar(254) NOT NULL UNIQUE,
            "PasswordHash" text NOT NULL
        );
        ALTER TABLE organization_memberships ADD CONSTRAINT "FK_memberships_customers"
            FOREIGN KEY ("MemberId") REFERENCES customers ("Id");
        CREATE TABLE employee_invitations (
            "TokenHash" varchar(64) PRIMARY KEY,
            "OrganizationId" uuid NOT NULL REFERENCES organizations ("Id") ON DELETE CASCADE,
            "Email" varchar(254) NOT NULL,
            "ExpiresAt" timestamptz NOT NULL
        );
        CREATE INDEX "IX_employee_invitations_OrganizationId" ON employee_invitations ("OrganizationId");
        """);

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("employee_invitations");
        migration.DropForeignKey("FK_memberships_customers", "organization_memberships");
        migration.DropTable("customers");
    }
}
