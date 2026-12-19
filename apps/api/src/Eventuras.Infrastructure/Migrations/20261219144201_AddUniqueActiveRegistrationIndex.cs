using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eventuras.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueActiveRegistrationIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Cancel surplus duplicates that are Draft or Verified and have no live order.
            // Keeper per user and event: non-draft first, then live order, then oldest.
            migrationBuilder.Sql(@"
WITH candidates AS (
    SELECT r.""RegistrationId"", r.""EventInfoId"", r.""UserId"", r.""Status"", r.""RegistrationTime"",
           EXISTS (SELECT 1 FROM ""Orders"" o
                   WHERE o.""RegistrationId"" = r.""RegistrationId"" AND o.""Status"" <> 3) AS has_live_order
    FROM ""Registrations"" r
    WHERE r.""Status"" <> 1
),
ranked AS (
    SELECT c.*,
           row_number() OVER (
               PARTITION BY c.""EventInfoId"", c.""UserId""
               ORDER BY (c.""Status"" <> 0) DESC,
                        c.has_live_order DESC,
                        c.""RegistrationTime"" ASC NULLS LAST,
                        c.""RegistrationId"" ASC) AS rn
    FROM candidates c
)
UPDATE ""Registrations"" r
SET ""Status"" = 1
FROM ranked
WHERE r.""RegistrationId"" = ranked.""RegistrationId""
  AND ranked.rn > 1
  AND ranked.""Status"" IN (0, 2)
  AND NOT ranked.has_live_order;
");

            // Anything left needs a person to decide; name it so they can.
            migrationBuilder.Sql(@"
DO $guard$
DECLARE
    offenders text;
BEGIN
    SELECT string_agg(format('event %s: registrations %s', d.""EventInfoId"", d.ids), '; ' ORDER BY d.""EventInfoId"", d.ids)
    INTO offenders
    FROM (
        SELECT ""EventInfoId"", string_agg(""RegistrationId""::text, ', ' ORDER BY ""RegistrationId"") AS ids
        FROM ""Registrations""
        WHERE ""Status"" <> 1
        GROUP BY ""EventInfoId"", ""UserId""
        HAVING count(*) > 1
    ) d;

    IF offenders IS NOT NULL THEN
        RAISE EXCEPTION 'Duplicate active registrations remain; resolve manually before migrating: %', offenders;
    END IF;
END
$guard$;
");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_EventInfoId_UserId",
                table: "Registrations",
                columns: new[] { "EventInfoId", "UserId" },
                unique: true,
                filter: "\"Status\" <> 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Registrations_EventInfoId_UserId",
                table: "Registrations");
        }
    }
}
