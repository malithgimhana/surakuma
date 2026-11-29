using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Surakuma.Infrastructure.Migrations;

[DbContext(typeof(CrisisDbContext))]
[Migration("20261129120000_AssessmentEmailRoutingAudit")]
public sealed class AssessmentEmailRoutingAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "NotificationDelivery", "SecurityEmail" })
        {
            migrationBuilder.AddColumn<string>("IntendedAddress", table, type: "nvarchar(256)", maxLength: 256, nullable: true);
            migrationBuilder.AddColumn<string>("DeliveryAddress", table, type: "nvarchar(256)", maxLength: 256, nullable: true);
            migrationBuilder.AddColumn<int>("ProviderStatus", table, type: "int", nullable: true);
        }
        migrationBuilder.AddColumn<string>("ProviderReference", "SecurityEmail", type: "nvarchar(4000)", maxLength: 4000, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "NotificationDelivery", "SecurityEmail" })
        {
            migrationBuilder.DropColumn("IntendedAddress", table);
            migrationBuilder.DropColumn("DeliveryAddress", table);
            migrationBuilder.DropColumn("ProviderStatus", table);
        }
        migrationBuilder.DropColumn("ProviderReference", "SecurityEmail");
    }
}
