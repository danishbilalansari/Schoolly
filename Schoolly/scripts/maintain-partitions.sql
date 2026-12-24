-- Phase 03: Yearly Partition Maintenance with Forced RLS & Branch Scope
-- Matches the existing schema partitions (student_attendance_2026, 2027, 2028, default).
-- Creates the next yearly partition if missing and enforces both school_isolation
-- and branch_scope RLS policies for school_app. Run as owner/migration role.

DO $$
DECLARE
    v_year  int  := extract(year FROM now())::int + 3;
    v_start date := make_date(v_year, 1, 1);
    v_end   date := make_date(v_year + 1, 1, 1);
    v_name  text := format('student_attendance_%s', v_year);
BEGIN
    IF to_regclass('app.' || v_name) IS NULL THEN
        EXECUTE format(
            'CREATE TABLE app.%I PARTITION OF app.student_attendance FOR VALUES FROM (%L) TO (%L);',
            v_name, v_start, v_end
        );
    END IF;

    EXECUTE format('ALTER TABLE app.%I ENABLE ROW LEVEL SECURITY;', v_name);
    EXECUTE format('ALTER TABLE app.%I FORCE ROW LEVEL SECURITY;', v_name);

    IF NOT EXISTS (
        SELECT 1 FROM pg_policies
        WHERE schemaname = 'app' AND tablename = v_name AND policyname = 'school_isolation'
    ) THEN
        EXECUTE format(
            'CREATE POLICY school_isolation ON app.%I TO school_app USING (school_id = app.current_school()) WITH CHECK (school_id = app.current_school());',
            v_name
        );
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_policies
        WHERE schemaname = 'app' AND tablename = v_name AND policyname = 'branch_scope'
    ) THEN
        EXECUTE format(
            'CREATE POLICY branch_scope ON app.%I AS RESTRICTIVE TO school_app USING ((campus_id IS NULL) OR app.campus_allowed(campus_id));',
            v_name
        );
    END IF;
END $$;
