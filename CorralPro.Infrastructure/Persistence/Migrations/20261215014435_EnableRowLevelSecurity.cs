using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnableRowLevelSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION current_farm_id()
                RETURNS uuid
                LANGUAGE sql
                STABLE
                AS $$
                    SELECT NULLIF(current_setting('app.farm_id', true), '')::uuid;
                $$;

                ALTER TABLE farms ENABLE ROW LEVEL SECURITY;
                ALTER TABLE farms FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS farm_isolation ON farms;
                CREATE POLICY farm_isolation ON farms
                    USING (current_farm_id() IS NULL OR id = current_farm_id())
                    WITH CHECK (current_farm_id() IS NULL OR id = current_farm_id());

                DO $$
                DECLARE
                    tbl_name text;
                    tenant_tables text[] := ARRAY[
                        'users',
                        'paddocks',
                        'animals',
                        'paddock_movements',
                        'milking_records',
                        'feeding_rations',
                        'animal_kardex_events',
                        'farm_audits',
                        'subscription_payments',
                        'integration_events'
                    ];
                BEGIN
                    FOREACH tbl_name IN ARRAY tenant_tables
                    LOOP
                        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY;', tbl_name);
                        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY;', tbl_name);
                        EXECUTE format('DROP POLICY IF EXISTS farm_isolation ON %I;', tbl_name);
                        EXECUTE format(
                            'CREATE POLICY farm_isolation ON %I USING (farm_id = current_farm_id()) WITH CHECK (farm_id = current_farm_id());',
                            tbl_name
                        );
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS farm_isolation ON farms;
                ALTER TABLE farms DISABLE ROW LEVEL SECURITY;

                DO $$
                DECLARE
                    tbl_name text;
                    tenant_tables text[] := ARRAY[
                        'users',
                        'paddocks',
                        'animals',
                        'paddock_movements',
                        'milking_records',
                        'feeding_rations',
                        'animal_kardex_events',
                        'farm_audits',
                        'subscription_payments',
                        'integration_events'
                    ];
                BEGIN
                    FOREACH tbl_name IN ARRAY tenant_tables
                    LOOP
                        EXECUTE format('DROP POLICY IF EXISTS farm_isolation ON %I;', tbl_name);
                        EXECUTE format('ALTER TABLE %I DISABLE ROW LEVEL SECURITY;', tbl_name);
                    END LOOP;
                END $$;

                DROP FUNCTION IF EXISTS current_farm_id();
                """);
        }
    }
}
