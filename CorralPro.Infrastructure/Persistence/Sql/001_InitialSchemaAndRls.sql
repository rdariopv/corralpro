-- ============================================================================
-- CorralPro — Initial PostgreSQL (Neon) Schema & Row-Level Security (RLS)
-- Aligns 1:1 with docs/02-DATABASE-SCHEMA.md (11 tables in B1 English)
-- ============================================================================

CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- 1. farms (Tenant root)
CREATE TABLE IF NOT EXISTS farms (
    id                      uuid PRIMARY KEY,
    name                    varchar(150) NOT NULL,
    nickname                varchar(60) NOT NULL,
    logo_url                varchar(500),
    owner_name              varchar(120) NOT NULL,
    default_cost_center_code varchar(50) NOT NULL DEFAULT 'FARM-GEN',
    currency_code           char(3) NOT NULL DEFAULT 'COP',
    timezone                varchar(64) NOT NULL DEFAULT 'America/Bogota',
    trial_ends_at           timestamptz NOT NULL,
    subscription_status     varchar(20) NOT NULL DEFAULT 'Trial',
    subscription_expires_at timestamptz,
    created_at              timestamptz NOT NULL DEFAULT now(),
    updated_at              timestamptz NOT NULL DEFAULT now(),
    deleted_at              timestamptz
);

-- 2. users
CREATE TABLE IF NOT EXISTS users (
    id              uuid PRIMARY KEY,
    farm_id         uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    full_name       varchar(120) NOT NULL,
    email           varchar(160) NOT NULL,
    phone           varchar(30),
    password_hash   varchar(255) NOT NULL,
    role            varchar(30) NOT NULL,
    is_active       boolean NOT NULL DEFAULT true,
    created_at      timestamptz NOT NULL DEFAULT now(),
    updated_at      timestamptz NOT NULL DEFAULT now(),
    deleted_at      timestamptz
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_users_farm_email ON users (farm_id, email) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_users_farm_role ON users (farm_id, role);

-- 3. paddocks
CREATE TABLE IF NOT EXISTS paddocks (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    code                varchar(40) NOT NULL,
    name                varchar(120) NOT NULL,
    area_hectares       numeric(8,3) NOT NULL CHECK (area_hectares > 0),
    forage_type         varchar(100),
    target_rest_days    integer NOT NULL DEFAULT 30 CHECK (target_rest_days > 0),
    status              varchar(20) NOT NULL DEFAULT 'Resting',
    cost_center_code    varchar(50) NOT NULL DEFAULT 'GRAZING',
    polygon_geojson     jsonb,
    last_entry_at       timestamptz,
    last_exit_at        timestamptz,
    created_at          timestamptz NOT NULL DEFAULT now(),
    updated_at          timestamptz NOT NULL DEFAULT now(),
    deleted_at          timestamptz
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_paddocks_farm_code ON paddocks (farm_id, code) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_paddocks_farm_status ON paddocks (farm_id, status);

-- 4. animals
CREATE TABLE IF NOT EXISTS animals (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    current_paddock_id  uuid REFERENCES paddocks(id) ON DELETE SET NULL,
    ear_tag             varchar(60) NOT NULL,
    name                varchar(100),
    breed               varchar(80),
    sex                 char(1) NOT NULL CHECK (sex IN ('F', 'M')),
    birth_date          date,
    weight_kg           numeric(7,2) CHECK (weight_kg >= 0),
    stage               varchar(30) NOT NULL DEFAULT 'MilkingCow',
    status              varchar(20) NOT NULL DEFAULT 'Active',
    cost_center_code    varchar(50) NOT NULL DEFAULT 'HERD',
    photo_url           varchar(500),
    created_at          timestamptz NOT NULL DEFAULT now(),
    updated_at          timestamptz NOT NULL DEFAULT now(),
    deleted_at          timestamptz
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_animals_farm_ear_tag ON animals (farm_id, ear_tag) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_animals_farm_paddock ON animals (farm_id, current_paddock_id);
CREATE INDEX IF NOT EXISTS ix_animals_farm_updated ON animals (farm_id, updated_at);

-- 5. paddock_movements
CREATE TABLE IF NOT EXISTS paddock_movements (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    paddock_id          uuid NOT NULL REFERENCES paddocks(id) ON DELETE RESTRICT,
    animal_id           uuid REFERENCES animals(id) ON DELETE RESTRICT,
    moved_by_user_id    uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    movement_type       varchar(15) NOT NULL CHECK (movement_type IN ('Entry', 'Exit')),
    head_count          integer NOT NULL DEFAULT 1 CHECK (head_count > 0),
    rest_days_achieved  integer,
    forage_kg_sqm       numeric(6,3),
    latitude            numeric(9,6),
    longitude           numeric(9,6),
    notes               varchar(300),
    moved_at            timestamptz NOT NULL,
    created_at          timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_paddock_movements_paddock ON paddock_movements (farm_id, paddock_id, moved_at DESC);
CREATE INDEX IF NOT EXISTS ix_paddock_movements_animal ON paddock_movements (farm_id, animal_id, moved_at DESC);

-- 6. milking_records
CREATE TABLE IF NOT EXISTS milking_records (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    animal_id           uuid NOT NULL REFERENCES animals(id) ON DELETE RESTRICT,
    recorded_by_user_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    session_shift       varchar(15) NOT NULL CHECK (session_shift IN ('AM', 'PM', 'Third')),
    milked_at           timestamptz NOT NULL,
    liters              numeric(7,2) NOT NULL CHECK (liters >= 0),
    capture_method      varchar(20) NOT NULL,
    voice_transcript    varchar(250),
    ocr_raw_text        varchar(250),
    photo_url           varchar(500),
    fat_percent         numeric(4,2),
    protein_percent     numeric(4,2),
    latitude            numeric(9,6),
    longitude           numeric(9,6),
    is_adjusted         boolean NOT NULL DEFAULT false,
    adjustment_reason   varchar(250),
    created_at          timestamptz NOT NULL DEFAULT now(),
    updated_at          timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_milking_records_farm_time ON milking_records (farm_id, milked_at DESC);
CREATE INDEX IF NOT EXISTS ix_milking_records_animal_time ON milking_records (farm_id, animal_id, milked_at DESC);

-- 7. feeding_rations
CREATE TABLE IF NOT EXISTS feeding_rations (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    animal_id           uuid REFERENCES animals(id) ON DELETE RESTRICT,
    paddock_id          uuid REFERENCES paddocks(id) ON DELETE RESTRICT,
    recorded_by_user_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    cost_center_code    varchar(50) NOT NULL DEFAULT 'FEEDING',
    feed_name           varchar(120) NOT NULL,
    quantity_kg         numeric(8,2) NOT NULL CHECK (quantity_kg > 0),
    unit_cost           numeric(12,2) NOT NULL DEFAULT 0,
    total_cost          numeric(14,2) NOT NULL DEFAULT 0,
    given_at            timestamptz NOT NULL,
    notes               varchar(300),
    created_at          timestamptz NOT NULL DEFAULT now(),
    CHECK (animal_id IS NOT NULL OR paddock_id IS NOT NULL)
);
CREATE INDEX IF NOT EXISTS ix_feeding_rations_farm_time ON feeding_rations (farm_id, given_at DESC);
CREATE INDEX IF NOT EXISTS ix_feeding_rations_farm_animal ON feeding_rations (farm_id, animal_id);

-- 8. animal_kardex_events
CREATE TABLE IF NOT EXISTS animal_kardex_events (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    animal_id           uuid NOT NULL REFERENCES animals(id) ON DELETE RESTRICT,
    recorded_by_user_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    event_type          varchar(30) NOT NULL,
    title               varchar(150) NOT NULL,
    description         text,
    quantity_value      numeric(10,2),
    unit                varchar(20),
    cost_amount         numeric(14,2) NOT NULL DEFAULT 0,
    photo_url           varchar(500),
    latitude            numeric(9,6),
    longitude           numeric(9,6),
    occurred_at         timestamptz NOT NULL,
    created_at          timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_kardex_farm_animal_time ON animal_kardex_events (farm_id, animal_id, occurred_at DESC);
CREATE INDEX IF NOT EXISTS ix_kardex_farm_type ON animal_kardex_events (farm_id, event_type);

-- 9. farm_audits
CREATE TABLE IF NOT EXISTS farm_audits (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    auditor_user_id     uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    paddock_id          uuid REFERENCES paddocks(id) ON DELETE SET NULL,
    audit_type          varchar(50) NOT NULL,
    score_percent       numeric(5,2) NOT NULL CHECK (score_percent >= 0 AND score_percent <= 100),
    status              varchar(20) NOT NULL DEFAULT 'Submitted',
    findings_summary    text,
    checklist_json      jsonb NOT NULL,
    photo_urls_json     jsonb NOT NULL DEFAULT '[]'::jsonb,
    latitude            numeric(9,6),
    longitude           numeric(9,6),
    audited_at          timestamptz NOT NULL,
    created_at          timestamptz NOT NULL DEFAULT now(),
    updated_at          timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_farm_audits_farm_time ON farm_audits (farm_id, audited_at DESC);
CREATE INDEX IF NOT EXISTS ix_farm_audits_farm_status ON farm_audits (farm_id, status);

-- 10. subscription_payments
CREATE TABLE IF NOT EXISTS subscription_payments (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    plan_code           varchar(40) NOT NULL,
    amount              numeric(12,2) NOT NULL CHECK (amount > 0),
    currency_code       char(3) NOT NULL DEFAULT 'COP',
    payment_method      varchar(20) NOT NULL DEFAULT 'QR',
    reference_code      varchar(80) NOT NULL UNIQUE,
    qr_payload          text NOT NULL,
    receipt_url         varchar(500),
    status              varchar(20) NOT NULL DEFAULT 'Pending',
    paid_at             timestamptz,
    verified_by_user_id uuid,
    created_at          timestamptz NOT NULL DEFAULT now(),
    updated_at          timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_payments_farm_status ON subscription_payments (farm_id, status, created_at DESC);

-- 11. integration_events (ERP-Ready Outbox)
CREATE TABLE IF NOT EXISTS integration_events (
    id                  uuid PRIMARY KEY,
    farm_id             uuid NOT NULL REFERENCES farms(id) ON DELETE RESTRICT,
    event_type          varchar(60) NOT NULL,
    event_version       varchar(10) NOT NULL DEFAULT 'v1',
    cost_center_code    varchar(50) NOT NULL,
    aggregate_type      varchar(50) NOT NULL,
    aggregate_id        uuid NOT NULL,
    payload             jsonb NOT NULL,
    status              varchar(20) NOT NULL DEFAULT 'Pending',
    retry_count         integer NOT NULL DEFAULT 0,
    last_error          text,
    occurred_at         timestamptz NOT NULL,
    published_at        timestamptz
);
CREATE INDEX IF NOT EXISTS ix_integration_events_pending ON integration_events (status, occurred_at) WHERE status = 'Pending';
CREATE INDEX IF NOT EXISTS ix_integration_events_farm_type ON integration_events (farm_id, event_type, occurred_at DESC);

-- ============================================================================
-- Row-Level Security (RLS) by farm_id
-- ============================================================================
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
