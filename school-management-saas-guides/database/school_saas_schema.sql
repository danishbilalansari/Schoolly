-- School Management SaaS: shared database, isolation by school_id
-- PostgreSQL 15 or later. Run once, on an empty database, as the owner/migration role.
BEGIN;
CREATE SCHEMA platform;
CREATE SCHEMA app;

-- ===== Platform (global) =====
CREATE TABLE platform.organizations (id uuid PRIMARY KEY DEFAULT gen_random_uuid(), name text NOT NULL);
CREATE TABLE platform.schools (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  organization_id uuid REFERENCES platform.organizations(id),
  name text NOT NULL, subdomain text NOT NULL UNIQUE,
  timezone text NOT NULL DEFAULT 'UTC', currency char(3) NOT NULL DEFAULT 'USD',
  status text NOT NULL DEFAULT 'trial' CHECK (status IN ('trial','active','suspended','closed')),
  created_at timestamptz NOT NULL DEFAULT now());
CREATE TABLE platform.users (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  email text, phone text UNIQUE, full_name text NOT NULL,
  password_hash text, mfa_secret_enc bytea, is_active boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now(),
  CHECK (email IS NOT NULL OR phone IS NOT NULL));
CREATE UNIQUE INDEX ON platform.users (lower(email));
CREATE TABLE platform.refresh_tokens (id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL REFERENCES platform.users(id), token_hash text NOT NULL UNIQUE,
  expires_at timestamptz NOT NULL, revoked_at timestamptz);
CREATE TABLE platform.plans (id uuid PRIMARY KEY DEFAULT gen_random_uuid(), name text NOT NULL UNIQUE,
  price_per_student numeric(14,2) NOT NULL, modules jsonb NOT NULL);
CREATE TABLE platform.subscriptions (id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  school_id uuid NOT NULL REFERENCES platform.schools(id), plan_id uuid NOT NULL REFERENCES platform.plans(id),
  starts_on date NOT NULL, ends_on date, status text NOT NULL DEFAULT 'active');

-- ===== Access-control catalogue (global, read-only for schools) =====
CREATE TABLE platform.permissions (
  key text PRIMARY KEY, module text NOT NULL, resource text NOT NULL, action text NOT NULL, description text NOT NULL,
  is_sensitive boolean NOT NULL DEFAULT false, requires_step_up boolean NOT NULL DEFAULT false, is_delegable boolean NOT NULL DEFAULT true,
  allowed_scopes text[] NOT NULL DEFAULT '{school,branch,section,children,self}');
CREATE TABLE platform.role_templates (
  key text PRIMARY KEY, name text NOT NULL UNIQUE, description text, audience text NOT NULL CHECK (audience IN ('staff','family')));
CREATE TABLE platform.role_template_permissions (
  role_key text NOT NULL REFERENCES platform.role_templates(key), permission_key text NOT NULL REFERENCES platform.permissions(key),
  scope text NOT NULL CHECK (scope IN ('school','branch','section','children','self')), PRIMARY KEY (role_key, permission_key));
CREATE TABLE platform.sod_rules (
  id serial PRIMARY KEY, permission_a text NOT NULL REFERENCES platform.permissions(key), permission_b text NOT NULL REFERENCES platform.permissions(key),
  level text NOT NULL CHECK (level IN ('block','warn')), reason text NOT NULL);
CREATE TABLE platform.default_policies (
  key text PRIMARY KEY, name text NOT NULL, description text, permission_pattern text NOT NULL, effect text NOT NULL,
  priority integer NOT NULL, condition jsonb NOT NULL, parameters jsonb, is_locked boolean NOT NULL DEFAULT false);

CREATE TABLE app.school_memberships (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  user_id uuid NOT NULL REFERENCES platform.users(id),
  status text NOT NULL DEFAULT 'active', all_campuses boolean NOT NULL DEFAULT false, permissions_version integer NOT NULL DEFAULT 1, joined_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, user_id));
CREATE INDEX ON app.school_memberships (user_id);

CREATE TABLE app.audit_logs (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id bigint GENERATED ALWAYS AS IDENTITY, occurred_at timestamptz NOT NULL DEFAULT now(),
  user_id uuid, action text NOT NULL, entity text NOT NULL, entity_id uuid, changes jsonb, ip inet,
  PRIMARY KEY (school_id, occurred_at, id)) PARTITION BY RANGE (occurred_at);

-- ===== Setup and access =====
CREATE TABLE app.campuses (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  code text NOT NULL,
  address text,
  city text,
  phone text,
  email text,
  is_main boolean NOT NULL DEFAULT false,
  status text NOT NULL DEFAULT 'active',
  opened_on date,
  principal_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, code)
);
CREATE TABLE app.academic_years (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  start_date date NOT NULL,
  end_date date NOT NULL,
  is_current boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name),
  CHECK (end_date > start_date)
);
CREATE TABLE app.terms (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  name text NOT NULL,
  start_date date NOT NULL,
  end_date date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, academic_year_id, name)
);
CREATE TABLE app.holidays (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  campus_id uuid,
  on_date date NOT NULL,
  name text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE NULLS NOT DISTINCT (school_id, on_date, name, campus_id)
);
CREATE TABLE app.user_campus_access (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, user_id, campus_id)
);
CREATE TABLE app.staff_campus_assignments (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  campus_id uuid NOT NULL,
  from_date date NOT NULL,
  to_date date,
  is_primary boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, staff_id, campus_id, from_date)
);
CREATE TABLE app.student_campus_transfers (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  from_campus_id uuid NOT NULL,
  to_campus_id uuid NOT NULL,
  from_section_id uuid,
  to_section_id uuid,
  status text NOT NULL DEFAULT 'requested',
  requested_by uuid NOT NULL,
  approved_by uuid,
  effective_date date NOT NULL,
  reason text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (from_campus_id <> to_campus_id)
);
CREATE TABLE app.rooms (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  campus_id uuid NOT NULL,
  name text NOT NULL,
  capacity integer,
  kind text NOT NULL DEFAULT 'classroom',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, campus_id, name)
);
CREATE TABLE app.departments (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  head_user_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.school_settings (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  campus_id uuid,
  key text NOT NULL,
  value jsonb NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE NULLS NOT DISTINCT (school_id, key, campus_id)
);
CREATE TABLE app.custom_field_definitions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  entity text NOT NULL,
  name text NOT NULL,
  data_type text NOT NULL,
  required boolean NOT NULL DEFAULT false,
  options jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, entity, name)
);
CREATE TABLE app.number_sequences (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  campus_id uuid,
  kind text NOT NULL,
  prefix text,
  next_value integer NOT NULL DEFAULT 1,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE NULLS NOT DISTINCT (school_id, kind, campus_id)
);
CREATE TABLE app.roles (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  description text,
  is_system boolean NOT NULL DEFAULT false,
  template_key text,
  is_active boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.role_permissions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  role_id uuid NOT NULL,
  permission text NOT NULL,
  scope text NOT NULL DEFAULT 'branch',
  conditions jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, role_id, permission),
  CHECK (scope IN ('school','branch','section','children','self'))
);
CREATE TABLE app.user_roles (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL,
  role_id uuid NOT NULL,
  campus_id uuid,
  starts_at timestamptz,
  expires_at timestamptz,
  granted_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE NULLS NOT DISTINCT (school_id, user_id, role_id, campus_id)
);
CREATE TABLE app.permission_overrides (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL,
  permission text NOT NULL,
  effect text NOT NULL,
  scope text NOT NULL DEFAULT 'branch',
  campus_id uuid,
  reason text NOT NULL,
  expires_at timestamptz,
  granted_by uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (effect IN ('allow','deny')),
  CHECK (scope IN ('school','branch','section','children','self'))
);
CREATE TABLE app.delegations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  from_user_id uuid NOT NULL,
  to_user_id uuid NOT NULL,
  role_id uuid,
  permissions jsonb,
  starts_at timestamptz NOT NULL,
  ends_at timestamptz NOT NULL,
  reason text,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (ends_at > starts_at),
  CHECK (from_user_id <> to_user_id)
);
CREATE TABLE app.access_policies (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  description text,
  permission_pattern text NOT NULL,
  effect text NOT NULL,
  priority integer NOT NULL DEFAULT 100,
  condition jsonb NOT NULL,
  parameters jsonb,
  is_enabled boolean NOT NULL DEFAULT true,
  is_locked boolean NOT NULL DEFAULT false,
  default_key text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name),
  CHECK (effect IN ('allow','deny','require_approval','require_step_up','require_reason'))
);
CREATE TABLE app.files (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  storage_key text NOT NULL,
  file_name text NOT NULL,
  mime_type text NOT NULL,
  size_bytes integer NOT NULL,
  scan_status text NOT NULL DEFAULT 'pending',
  uploaded_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, storage_key)
);

-- ===== Admissions and students =====
CREATE TABLE app.enquiries (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  child_name text NOT NULL,
  guardian_name text NOT NULL,
  phone text NOT NULL,
  email text,
  source text,
  stage text NOT NULL DEFAULT 'new',
  assigned_to uuid,
  next_follow_up date,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.enquiry_followups (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  enquiry_id uuid NOT NULL,
  note text NOT NULL,
  done_by uuid,
  done_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.applications (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  enquiry_id uuid,
  academic_year_id uuid NOT NULL,
  class_id uuid NOT NULL,
  application_no text NOT NULL,
  applicant jsonb NOT NULL,
  status text NOT NULL DEFAULT 'submitted',
  score numeric(9,2),
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, application_no)
);
CREATE TABLE app.application_documents (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  application_id uuid NOT NULL,
  file_id uuid NOT NULL,
  doc_type text NOT NULL,
  verified boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.admission_tests (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  application_id uuid NOT NULL,
  scheduled_at timestamptz NOT NULL,
  score numeric(9,2),
  remarks text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.students (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid,
  campus_id uuid NOT NULL,
  admission_no text NOT NULL,
  first_name text NOT NULL,
  last_name text,
  date_of_birth date NOT NULL,
  gender text,
  admission_date date NOT NULL,
  status text NOT NULL DEFAULT 'active',
  photo_file_id uuid,
  custom jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, admission_no),
  UNIQUE (school_id, user_id)
);
CREATE TABLE app.guardians (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid,
  full_name text NOT NULL,
  phone text NOT NULL,
  email text,
  occupation text,
  address text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, user_id)
);
CREATE TABLE app.student_guardians (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  guardian_id uuid NOT NULL,
  relation text NOT NULL,
  is_primary boolean NOT NULL DEFAULT false,
  can_pickup boolean NOT NULL DEFAULT true,
  has_portal_access boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, student_id, guardian_id)
);
CREATE TABLE app.student_documents (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  file_id uuid NOT NULL,
  doc_type text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.student_consents (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  guardian_id uuid NOT NULL,
  consent_type text NOT NULL,
  granted boolean NOT NULL,
  decided_at timestamptz NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.certificates (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  kind text NOT NULL,
  serial_no text NOT NULL,
  verification_code text NOT NULL,
  issued_on date NOT NULL,
  file_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, serial_no),
  UNIQUE (school_id, verification_code)
);

-- ===== Academics and timetable =====
CREATE TABLE app.classes (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  level integer NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.sections (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  class_id uuid NOT NULL,
  campus_id uuid NOT NULL,
  name text NOT NULL,
  class_teacher_id uuid,
  room_id uuid,
  capacity integer,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, academic_year_id, class_id, campus_id, name)
);
CREATE TABLE app.subjects (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  code text NOT NULL,
  name text NOT NULL,
  department_id uuid,
  is_elective boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, code)
);
CREATE TABLE app.class_subjects (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  class_id uuid NOT NULL,
  subject_id uuid NOT NULL,
  weekly_periods integer NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, academic_year_id, class_id, subject_id)
);
CREATE TABLE app.enrollments (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  academic_year_id uuid NOT NULL,
  section_id uuid NOT NULL,
  roll_no text,
  status text NOT NULL DEFAULT 'active',
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, student_id, academic_year_id)
);
CREATE TABLE app.student_subjects (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  enrollment_id uuid NOT NULL,
  subject_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, enrollment_id, subject_id)
);
CREATE TABLE app.teacher_assignments (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  section_id uuid NOT NULL,
  subject_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, staff_id, section_id, subject_id)
);
CREATE TABLE app.syllabus_units (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  class_subject_id uuid NOT NULL,
  title text NOT NULL,
  position integer NOT NULL,
  completed_on date,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.lesson_plans (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  assignment_id uuid NOT NULL,
  unit_id uuid,
  plan_date date NOT NULL,
  content text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  approved_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.calendar_events (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  title text NOT NULL,
  starts_at timestamptz NOT NULL,
  ends_at timestamptz NOT NULL,
  audience jsonb,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.periods (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  campus_id uuid NOT NULL,
  name text NOT NULL,
  starts time NOT NULL,
  ends time NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, campus_id, name),
  CHECK (ends > starts)
);
CREATE TABLE app.timetables (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  name text NOT NULL,
  effective_from date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.timetable_entries (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  timetable_id uuid NOT NULL,
  section_id uuid NOT NULL,
  period_id uuid NOT NULL,
  weekday integer NOT NULL,
  subject_id uuid NOT NULL,
  staff_id uuid NOT NULL,
  room_id uuid,
  group_name text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, timetable_id, weekday, period_id, staff_id),
  UNIQUE (school_id, timetable_id, weekday, period_id, room_id),
  UNIQUE NULLS NOT DISTINCT (school_id, timetable_id, weekday, period_id, section_id, group_name),
  CHECK (weekday BETWEEN 1 AND 7)
);
CREATE TABLE app.substitutions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  entry_id uuid NOT NULL,
  on_date date NOT NULL,
  substitute_staff_id uuid NOT NULL,
  reason text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, entry_id, on_date)
);

-- ===== Attendance and leave =====
CREATE TABLE app.student_attendance (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  enrollment_id uuid NOT NULL,
  on_date date NOT NULL,
  period_id uuid,
  status text NOT NULL,
  source text NOT NULL DEFAULT 'manual',
  marked_by uuid,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id, on_date),
  UNIQUE NULLS NOT DISTINCT (school_id, enrollment_id, on_date, period_id),
  CHECK (status IN ('present','absent','late','half_day','excused'))
) PARTITION BY RANGE (on_date);
CREATE TABLE app.staff_attendance (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  on_date date NOT NULL,
  check_in timestamptz,
  check_out timestamptz,
  status text NOT NULL,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, staff_id, on_date)
);
CREATE TABLE app.attendance_devices (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  campus_id uuid NOT NULL,
  name text NOT NULL,
  kind text NOT NULL,
  external_id text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, external_id)
);
CREATE TABLE app.leave_types (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  applies_to text NOT NULL,
  annual_quota numeric(9,2),
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name, applies_to)
);
CREATE TABLE app.leave_requests (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  leave_type_id uuid NOT NULL,
  student_id uuid,
  staff_id uuid,
  from_date date NOT NULL,
  to_date date NOT NULL,
  reason text,
  status text NOT NULL DEFAULT 'pending',
  decided_by uuid,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (num_nonnulls(student_id,staff_id) = 1),
  CHECK (to_date >= from_date)
);
CREATE TABLE app.leave_balances (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  leave_type_id uuid NOT NULL,
  year integer NOT NULL,
  entitled numeric(9,2) NOT NULL,
  used numeric(9,2) NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, staff_id, leave_type_id, year)
);

-- ===== Examinations =====
CREATE TABLE app.grading_scales (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.grade_bands (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  scale_id uuid NOT NULL,
  grade text NOT NULL,
  min_percent numeric(9,2) NOT NULL,
  max_percent numeric(9,2) NOT NULL,
  points numeric(9,2),
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, scale_id, grade)
);
CREATE TABLE app.exams (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  term_id uuid,
  name text NOT NULL,
  scale_id uuid NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  published_at timestamptz,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, academic_year_id, name)
);
CREATE TABLE app.exam_papers (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  exam_id uuid NOT NULL,
  class_id uuid NOT NULL,
  subject_id uuid NOT NULL,
  starts_at timestamptz,
  room_id uuid,
  max_marks numeric(9,2) NOT NULL,
  pass_marks numeric(9,2) NOT NULL,
  weight numeric(9,2) NOT NULL DEFAULT 100,
  locked boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, exam_id, class_id, subject_id),
  CHECK (pass_marks <= max_marks)
);
CREATE TABLE app.invigilations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  paper_id uuid NOT NULL,
  staff_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, paper_id, staff_id)
);
CREATE TABLE app.marks (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  paper_id uuid NOT NULL,
  enrollment_id uuid NOT NULL,
  marks_obtained numeric(9,2),
  is_absent boolean NOT NULL DEFAULT false,
  entered_by uuid,
  verified_by uuid,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, paper_id, enrollment_id),
  CHECK (marks_obtained >= 0)
);
CREATE TABLE app.report_cards (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  exam_id uuid NOT NULL,
  enrollment_id uuid NOT NULL,
  total numeric(9,2) NOT NULL,
  percentage numeric(9,2) NOT NULL,
  grade text,
  rank integer,
  remarks text,
  file_id uuid,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, exam_id, enrollment_id)
);

-- ===== Learning =====
CREATE TABLE app.courses (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  assignment_id uuid NOT NULL,
  title text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, assignment_id, title)
);
CREATE TABLE app.course_materials (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  course_id uuid NOT NULL,
  title text NOT NULL,
  kind text NOT NULL,
  file_id uuid,
  url text,
  published_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.homework (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  course_id uuid NOT NULL,
  title text NOT NULL,
  instructions text,
  due_at timestamptz NOT NULL,
  max_marks numeric(9,2),
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.homework_submissions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  homework_id uuid NOT NULL,
  enrollment_id uuid NOT NULL,
  file_id uuid,
  body text,
  submitted_at timestamptz NOT NULL,
  score numeric(9,2),
  feedback text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, homework_id, enrollment_id)
);
CREATE TABLE app.questions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  subject_id uuid NOT NULL,
  kind text NOT NULL,
  body jsonb NOT NULL,
  answer_key jsonb NOT NULL,
  marks numeric(9,2) NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.online_tests (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  course_id uuid NOT NULL,
  title text NOT NULL,
  opens_at timestamptz NOT NULL,
  closes_at timestamptz NOT NULL,
  duration_minutes integer NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.online_test_questions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  test_id uuid NOT NULL,
  question_id uuid NOT NULL,
  position integer NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, test_id, question_id)
);
CREATE TABLE app.test_attempts (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  test_id uuid NOT NULL,
  enrollment_id uuid NOT NULL,
  started_at timestamptz NOT NULL,
  submitted_at timestamptz,
  answers jsonb,
  score numeric(9,2),
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, test_id, enrollment_id)
);
CREATE TABLE app.live_classes (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  course_id uuid NOT NULL,
  starts_at timestamptz NOT NULL,
  join_url text NOT NULL,
  recording_url text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Fees =====
CREATE TABLE app.fee_heads (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.fee_plans (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  class_id uuid,
  name text NOT NULL,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, academic_year_id, name)
);
CREATE TABLE app.fee_plan_items (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  fee_plan_id uuid NOT NULL,
  fee_head_id uuid NOT NULL,
  amount numeric(14,2) NOT NULL,
  due_date date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (amount >= 0)
);
CREATE TABLE app.student_fee_plans (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  enrollment_id uuid NOT NULL,
  fee_plan_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, enrollment_id, fee_plan_id)
);
CREATE TABLE app.concessions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  fee_head_id uuid,
  percent numeric(9,2),
  amount numeric(14,2),
  reason text NOT NULL,
  approved_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (num_nonnulls(percent,amount) = 1)
);
CREATE TABLE app.invoices (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  invoice_no text NOT NULL,
  issued_on date NOT NULL,
  due_date date NOT NULL,
  total numeric(14,2) NOT NULL,
  status text NOT NULL DEFAULT 'open',
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, invoice_no),
  CHECK (total >= 0)
);
CREATE TABLE app.invoice_lines (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  invoice_id uuid NOT NULL,
  fee_head_id uuid NOT NULL,
  description text,
  amount numeric(14,2) NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.payments (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  receipt_no text NOT NULL,
  amount numeric(14,2) NOT NULL,
  method text NOT NULL,
  gateway_ref text,
  idempotency_key text NOT NULL,
  paid_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'confirmed',
  received_by uuid,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, receipt_no),
  UNIQUE (school_id, idempotency_key),
  UNIQUE (school_id, gateway_ref),
  CHECK (amount > 0)
);
CREATE TABLE app.payment_allocations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  payment_id uuid NOT NULL,
  invoice_id uuid NOT NULL,
  amount numeric(14,2) NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, payment_id, invoice_id),
  CHECK (amount > 0)
);
CREATE TABLE app.refunds (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  payment_id uuid NOT NULL,
  amount numeric(14,2) NOT NULL,
  reason text NOT NULL,
  approved_by uuid NOT NULL,
  refunded_at timestamptz,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (amount > 0)
);

-- ===== Accounting =====
CREATE TABLE app.accounts (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  code text NOT NULL,
  name text NOT NULL,
  kind text NOT NULL,
  parent_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, code)
);
CREATE TABLE app.journal_entries (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  entry_no text NOT NULL,
  entry_date date NOT NULL,
  memo text,
  posted_at timestamptz,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, entry_no)
);
CREATE TABLE app.journal_lines (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  entry_id uuid NOT NULL,
  account_id uuid NOT NULL,
  debit numeric(14,2) NOT NULL DEFAULT 0,
  credit numeric(14,2) NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (debit >= 0 AND credit >= 0 AND (debit = 0) <> (credit = 0))
);
CREATE TABLE app.budgets (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  academic_year_id uuid NOT NULL,
  account_id uuid NOT NULL,
  department_id uuid,
  amount numeric(14,2) NOT NULL,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.expenses (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  account_id uuid NOT NULL,
  vendor_id uuid,
  amount numeric(14,2) NOT NULL,
  spent_on date NOT NULL,
  status text NOT NULL DEFAULT 'pending',
  approved_by uuid,
  file_id uuid,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== HR and payroll =====
CREATE TABLE app.staff (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid,
  campus_id uuid NOT NULL,
  department_id uuid,
  employee_no text NOT NULL,
  full_name text NOT NULL,
  designation text NOT NULL,
  joined_on date NOT NULL,
  left_on date,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, employee_no),
  UNIQUE (school_id, user_id)
);
CREATE TABLE app.staff_documents (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  file_id uuid NOT NULL,
  doc_type text NOT NULL,
  expires_on date,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.job_openings (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  title text NOT NULL,
  department_id uuid,
  status text NOT NULL DEFAULT 'open',
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.job_applicants (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  opening_id uuid NOT NULL,
  full_name text NOT NULL,
  email text NOT NULL,
  stage text NOT NULL DEFAULT 'applied',
  cv_file_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.appraisals (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  period text NOT NULL,
  reviewer_id uuid NOT NULL,
  rating numeric(9,2),
  notes text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.trainings (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  title text NOT NULL,
  completed_on date,
  expires_on date,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.salary_components (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  kind text NOT NULL,
  taxable boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.salary_structures (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  effective_from date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, staff_id, effective_from)
);
CREATE TABLE app.salary_structure_items (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  structure_id uuid NOT NULL,
  component_id uuid NOT NULL,
  amount numeric(14,2) NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, structure_id, component_id)
);
CREATE TABLE app.payroll_runs (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  year integer NOT NULL,
  month integer NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  approved_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, year, month),
  CHECK (month BETWEEN 1 AND 12)
);
CREATE TABLE app.payslips (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  run_id uuid NOT NULL,
  staff_id uuid NOT NULL,
  gross numeric(14,2) NOT NULL,
  deductions numeric(14,2) NOT NULL,
  net numeric(14,2) NOT NULL,
  file_id uuid,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, run_id, staff_id)
);
CREATE TABLE app.payslip_lines (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  payslip_id uuid NOT NULL,
  component_id uuid NOT NULL,
  amount numeric(14,2) NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.staff_loans (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  principal numeric(14,2) NOT NULL,
  instalment numeric(14,2) NOT NULL,
  outstanding numeric(14,2) NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Communication =====
CREATE TABLE app.announcements (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  title text NOT NULL,
  body text NOT NULL,
  audience jsonb NOT NULL,
  publish_at timestamptz NOT NULL,
  created_by_user uuid NOT NULL,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.announcement_receipts (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  announcement_id uuid NOT NULL,
  user_id uuid NOT NULL,
  read_at timestamptz NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, announcement_id, user_id)
);
CREATE TABLE app.message_templates (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  channel text NOT NULL,
  body text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name, channel)
);
CREATE TABLE app.outbound_messages (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid,
  channel text NOT NULL,
  recipient text NOT NULL,
  body text NOT NULL,
  status text NOT NULL DEFAULT 'queued',
  provider_ref text,
  sent_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.conversations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  subject text,
  student_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.conversation_members (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  conversation_id uuid NOT NULL,
  user_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, conversation_id, user_id)
);
CREATE TABLE app.messages (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  conversation_id uuid NOT NULL,
  sender_id uuid NOT NULL,
  body text NOT NULL,
  sent_at timestamptz NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.meeting_slots (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  staff_id uuid NOT NULL,
  starts_at timestamptz NOT NULL,
  guardian_id uuid,
  student_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, staff_id, starts_at)
);
CREATE TABLE app.surveys (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  title text NOT NULL,
  questions jsonb NOT NULL,
  closes_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.survey_responses (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  survey_id uuid NOT NULL,
  user_id uuid NOT NULL,
  answers jsonb NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, survey_id, user_id)
);

-- ===== Transport, library, hostel =====
CREATE TABLE app.vehicles (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  reg_no text NOT NULL,
  capacity integer NOT NULL,
  insurance_expiry date,
  fitness_expiry date,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, reg_no)
);
CREATE TABLE app.routes (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  vehicle_id uuid,
  driver_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.route_stops (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  route_id uuid NOT NULL,
  name text NOT NULL,
  position integer NOT NULL,
  latitude numeric(9,6),
  longitude numeric(9,6),
  pickup_time time,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, route_id, position)
);
CREATE TABLE app.transport_allocations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  enrollment_id uuid NOT NULL,
  stop_id uuid NOT NULL,
  from_date date NOT NULL,
  to_date date,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.boarding_events (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  allocation_id uuid NOT NULL,
  kind text NOT NULL,
  occurred_at timestamptz NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.vehicle_logs (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  vehicle_id uuid NOT NULL,
  kind text NOT NULL,
  logged_on date NOT NULL,
  cost numeric(14,2),
  notes text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.books (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  isbn text,
  title text NOT NULL,
  author text,
  category text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.book_copies (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  book_id uuid NOT NULL,
  barcode text NOT NULL,
  status text NOT NULL DEFAULT 'available',
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, barcode)
);
CREATE TABLE app.book_loans (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  copy_id uuid NOT NULL,
  student_id uuid,
  staff_id uuid,
  issued_on date NOT NULL,
  due_on date NOT NULL,
  returned_on date,
  fine numeric(14,2) NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  CHECK (num_nonnulls(student_id,staff_id) = 1)
);
CREATE TABLE app.book_reservations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  book_id uuid NOT NULL,
  user_id uuid NOT NULL,
  reserved_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'waiting',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.hostels (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  warden_id uuid,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.hostel_beds (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  hostel_id uuid NOT NULL,
  room_no text NOT NULL,
  bed_no text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, hostel_id, room_no, bed_no)
);
CREATE TABLE app.hostel_allocations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  bed_id uuid NOT NULL,
  student_id uuid NOT NULL,
  from_date date NOT NULL,
  to_date date,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.outpasses (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  leaves_at timestamptz NOT NULL,
  returns_by timestamptz NOT NULL,
  returned_at timestamptz,
  approved_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Inventory and assets =====
CREATE TABLE app.vendors (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  phone text,
  email text,
  tax_id text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.items (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  sku text NOT NULL,
  name text NOT NULL,
  unit text NOT NULL,
  min_stock numeric(9,2) NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, sku)
);
CREATE TABLE app.stores (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  campus_id uuid NOT NULL,
  name text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, campus_id, name)
);
CREATE TABLE app.stock_movements (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  store_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(9,2) NOT NULL,
  kind text NOT NULL,
  moved_at timestamptz NOT NULL,
  reference text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.purchase_requests (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  requested_by uuid NOT NULL,
  items jsonb NOT NULL,
  status text NOT NULL DEFAULT 'pending',
  approved_by uuid,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.purchase_orders (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  vendor_id uuid NOT NULL,
  request_id uuid,
  po_no text NOT NULL,
  total numeric(14,2) NOT NULL,
  status text NOT NULL DEFAULT 'open',
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, po_no)
);
CREATE TABLE app.assets (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  tag text NOT NULL,
  name text NOT NULL,
  purchased_on date,
  cost numeric(14,2),
  room_id uuid,
  assigned_staff_id uuid,
  status text NOT NULL DEFAULT 'in_use',
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, tag)
);
CREATE TABLE app.maintenance_requests (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  asset_id uuid,
  room_id uuid,
  description text NOT NULL,
  status text NOT NULL DEFAULT 'open',
  reported_by uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Health, behaviour, front office =====
CREATE TABLE app.health_profiles (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  blood_group text,
  allergies text,
  conditions text,
  emergency_plan text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, student_id)
);
CREATE TABLE app.immunizations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  vaccine text NOT NULL,
  given_on date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.clinic_visits (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  visited_at timestamptz NOT NULL,
  complaint text NOT NULL,
  action_taken text,
  recorded_by uuid NOT NULL,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.counselling_notes (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  counsellor_id uuid NOT NULL,
  note text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.incidents (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  category text NOT NULL,
  severity text,
  description text NOT NULL,
  occurred_at timestamptz NOT NULL,
  reported_by uuid,
  status text NOT NULL DEFAULT 'open',
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.disciplinary_actions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  incident_id uuid NOT NULL,
  action text NOT NULL,
  from_date date,
  to_date date,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.merit_points (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  points integer NOT NULL,
  reason text NOT NULL,
  awarded_by uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.visitors (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  full_name text NOT NULL,
  phone text,
  purpose text NOT NULL,
  host_user_id uuid,
  in_at timestamptz NOT NULL,
  out_at timestamptz,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.gate_passes (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  guardian_id uuid,
  issued_by uuid NOT NULL,
  exit_at timestamptz NOT NULL,
  reason text NOT NULL,
  campus_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.complaints (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  raised_by uuid NOT NULL,
  subject text NOT NULL,
  body text NOT NULL,
  status text NOT NULL DEFAULT 'open',
  due_at timestamptz,
  assigned_to uuid,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Activities, cafeteria, alumni =====
CREATE TABLE app.activities (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  kind text NOT NULL,
  coordinator_id uuid,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, name)
);
CREATE TABLE app.activity_members (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  activity_id uuid NOT NULL,
  student_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, activity_id, student_id)
);
CREATE TABLE app.events (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  title text NOT NULL,
  starts_at timestamptz NOT NULL,
  fee numeric(14,2) NOT NULL DEFAULT 0,
  needs_consent boolean NOT NULL DEFAULT false,
  campus_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.event_registrations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  event_id uuid NOT NULL,
  student_id uuid NOT NULL,
  consented_by uuid,
  status text NOT NULL DEFAULT 'registered',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, event_id, student_id)
);
CREATE TABLE app.wallets (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid NOT NULL,
  balance numeric(14,2) NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, student_id),
  CHECK (balance >= 0)
);
CREATE TABLE app.wallet_transactions (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  wallet_id uuid NOT NULL,
  amount numeric(14,2) NOT NULL,
  kind text NOT NULL,
  reference text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.menu_items (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  price numeric(14,2) NOT NULL,
  allergens text,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.alumni (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  student_id uuid,
  full_name text NOT NULL,
  graduation_year integer NOT NULL,
  email text,
  contact_consent boolean NOT NULL DEFAULT false,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.donations (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  alumni_id uuid,
  amount numeric(14,2) NOT NULL,
  donated_on date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Workflow and integrations =====
CREATE TABLE app.approval_requests (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  entity text NOT NULL,
  entity_id uuid NOT NULL,
  requested_by uuid NOT NULL,
  status text NOT NULL DEFAULT 'pending',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.approval_steps (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  request_id uuid NOT NULL,
  step_no integer NOT NULL,
  approver_id uuid NOT NULL,
  decision text,
  decided_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, request_id, step_no)
);
CREATE TABLE app.notifications (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL,
  title text NOT NULL,
  body text,
  read_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.api_clients (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  name text NOT NULL,
  key_hash text NOT NULL,
  scopes jsonb NOT NULL,
  revoked_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id),
  UNIQUE (school_id, key_hash)
);
CREATE TABLE app.webhooks (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  url text NOT NULL,
  events jsonb NOT NULL,
  secret_ref text NOT NULL,
  active boolean NOT NULL DEFAULT true,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.outbox_events (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  event_type text NOT NULL,
  payload jsonb NOT NULL,
  processed_at timestamptz,
  attempts integer NOT NULL DEFAULT 0,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);
CREATE TABLE app.import_jobs (
  school_id uuid NOT NULL REFERENCES platform.schools(id),
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  kind text NOT NULL,
  file_id uuid NOT NULL,
  status text NOT NULL DEFAULT 'queued',
  errors jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (school_id, id)
);

-- ===== Partitions (add new ones yearly, then re-run the RLS block for them) =====
CREATE TABLE app.student_attendance_2026 PARTITION OF app.student_attendance FOR VALUES FROM ('2026-01-01') TO ('2027-01-01');
CREATE TABLE app.student_attendance_2027 PARTITION OF app.student_attendance FOR VALUES FROM ('2027-01-01') TO ('2028-01-01');
CREATE TABLE app.student_attendance_2028 PARTITION OF app.student_attendance FOR VALUES FROM ('2028-01-01') TO ('2029-01-01');
CREATE TABLE app.student_attendance_default PARTITION OF app.student_attendance DEFAULT;
CREATE TABLE app.audit_logs_2026 PARTITION OF app.audit_logs FOR VALUES FROM ('2026-01-01') TO ('2027-01-01');
CREATE TABLE app.audit_logs_2027 PARTITION OF app.audit_logs FOR VALUES FROM ('2027-01-01') TO ('2028-01-01');
CREATE TABLE app.audit_logs_2028 PARTITION OF app.audit_logs FOR VALUES FROM ('2028-01-01') TO ('2029-01-01');
CREATE TABLE app.audit_logs_default PARTITION OF app.audit_logs DEFAULT;

-- ===== Foreign keys (always include school_id) =====
ALTER TABLE app.campuses ADD FOREIGN KEY (school_id, principal_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.terms ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.holidays ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.holidays ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.user_campus_access ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.user_campus_access ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.staff_campus_assignments ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.staff_campus_assignments ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, from_campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, to_campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, from_section_id) REFERENCES app.sections (school_id, id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, to_section_id) REFERENCES app.sections (school_id, id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, requested_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.student_campus_transfers ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.rooms ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.departments ADD FOREIGN KEY (school_id, head_user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.school_settings ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.number_sequences ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.role_permissions ADD FOREIGN KEY (school_id, role_id) REFERENCES app.roles (school_id, id);
ALTER TABLE app.user_roles ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.user_roles ADD FOREIGN KEY (school_id, role_id) REFERENCES app.roles (school_id, id);
ALTER TABLE app.user_roles ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.user_roles ADD FOREIGN KEY (school_id, granted_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.permission_overrides ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.permission_overrides ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.permission_overrides ADD FOREIGN KEY (school_id, granted_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.delegations ADD FOREIGN KEY (school_id, from_user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.delegations ADD FOREIGN KEY (school_id, to_user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.delegations ADD FOREIGN KEY (school_id, role_id) REFERENCES app.roles (school_id, id);
ALTER TABLE app.files ADD FOREIGN KEY (school_id, uploaded_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.enquiries ADD FOREIGN KEY (school_id, assigned_to) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.enquiries ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.enquiry_followups ADD FOREIGN KEY (school_id, enquiry_id) REFERENCES app.enquiries (school_id, id);
ALTER TABLE app.enquiry_followups ADD FOREIGN KEY (school_id, done_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.applications ADD FOREIGN KEY (school_id, enquiry_id) REFERENCES app.enquiries (school_id, id);
ALTER TABLE app.applications ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.applications ADD FOREIGN KEY (school_id, class_id) REFERENCES app.classes (school_id, id);
ALTER TABLE app.applications ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.application_documents ADD FOREIGN KEY (school_id, application_id) REFERENCES app.applications (school_id, id);
ALTER TABLE app.application_documents ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.admission_tests ADD FOREIGN KEY (school_id, application_id) REFERENCES app.applications (school_id, id);
ALTER TABLE app.students ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.students ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.students ADD FOREIGN KEY (school_id, photo_file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.guardians ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.student_guardians ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.student_guardians ADD FOREIGN KEY (school_id, guardian_id) REFERENCES app.guardians (school_id, id);
ALTER TABLE app.student_documents ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.student_documents ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.student_consents ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.student_consents ADD FOREIGN KEY (school_id, guardian_id) REFERENCES app.guardians (school_id, id);
ALTER TABLE app.certificates ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.certificates ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.sections ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.sections ADD FOREIGN KEY (school_id, class_id) REFERENCES app.classes (school_id, id);
ALTER TABLE app.sections ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.sections ADD FOREIGN KEY (school_id, class_teacher_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.sections ADD FOREIGN KEY (school_id, room_id) REFERENCES app.rooms (school_id, id);
ALTER TABLE app.subjects ADD FOREIGN KEY (school_id, department_id) REFERENCES app.departments (school_id, id);
ALTER TABLE app.class_subjects ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.class_subjects ADD FOREIGN KEY (school_id, class_id) REFERENCES app.classes (school_id, id);
ALTER TABLE app.class_subjects ADD FOREIGN KEY (school_id, subject_id) REFERENCES app.subjects (school_id, id);
ALTER TABLE app.enrollments ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.enrollments ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.enrollments ADD FOREIGN KEY (school_id, section_id) REFERENCES app.sections (school_id, id);
ALTER TABLE app.enrollments ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.student_subjects ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.student_subjects ADD FOREIGN KEY (school_id, subject_id) REFERENCES app.subjects (school_id, id);
ALTER TABLE app.teacher_assignments ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.teacher_assignments ADD FOREIGN KEY (school_id, section_id) REFERENCES app.sections (school_id, id);
ALTER TABLE app.teacher_assignments ADD FOREIGN KEY (school_id, subject_id) REFERENCES app.subjects (school_id, id);
ALTER TABLE app.syllabus_units ADD FOREIGN KEY (school_id, class_subject_id) REFERENCES app.class_subjects (school_id, id);
ALTER TABLE app.lesson_plans ADD FOREIGN KEY (school_id, assignment_id) REFERENCES app.teacher_assignments (school_id, id);
ALTER TABLE app.lesson_plans ADD FOREIGN KEY (school_id, unit_id) REFERENCES app.syllabus_units (school_id, id);
ALTER TABLE app.lesson_plans ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.calendar_events ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.periods ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.timetables ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.timetables ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.timetable_entries ADD FOREIGN KEY (school_id, timetable_id) REFERENCES app.timetables (school_id, id);
ALTER TABLE app.timetable_entries ADD FOREIGN KEY (school_id, section_id) REFERENCES app.sections (school_id, id);
ALTER TABLE app.timetable_entries ADD FOREIGN KEY (school_id, period_id) REFERENCES app.periods (school_id, id);
ALTER TABLE app.timetable_entries ADD FOREIGN KEY (school_id, subject_id) REFERENCES app.subjects (school_id, id);
ALTER TABLE app.timetable_entries ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.timetable_entries ADD FOREIGN KEY (school_id, room_id) REFERENCES app.rooms (school_id, id);
ALTER TABLE app.substitutions ADD FOREIGN KEY (school_id, entry_id) REFERENCES app.timetable_entries (school_id, id);
ALTER TABLE app.substitutions ADD FOREIGN KEY (school_id, substitute_staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.student_attendance ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.student_attendance ADD FOREIGN KEY (school_id, period_id) REFERENCES app.periods (school_id, id);
ALTER TABLE app.student_attendance ADD FOREIGN KEY (school_id, marked_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.student_attendance ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.staff_attendance ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.staff_attendance ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.attendance_devices ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.leave_requests ADD FOREIGN KEY (school_id, leave_type_id) REFERENCES app.leave_types (school_id, id);
ALTER TABLE app.leave_requests ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.leave_requests ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.leave_requests ADD FOREIGN KEY (school_id, decided_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.leave_requests ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.leave_balances ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.leave_balances ADD FOREIGN KEY (school_id, leave_type_id) REFERENCES app.leave_types (school_id, id);
ALTER TABLE app.grade_bands ADD FOREIGN KEY (school_id, scale_id) REFERENCES app.grading_scales (school_id, id);
ALTER TABLE app.exams ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.exams ADD FOREIGN KEY (school_id, term_id) REFERENCES app.terms (school_id, id);
ALTER TABLE app.exams ADD FOREIGN KEY (school_id, scale_id) REFERENCES app.grading_scales (school_id, id);
ALTER TABLE app.exams ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.exam_papers ADD FOREIGN KEY (school_id, exam_id) REFERENCES app.exams (school_id, id);
ALTER TABLE app.exam_papers ADD FOREIGN KEY (school_id, class_id) REFERENCES app.classes (school_id, id);
ALTER TABLE app.exam_papers ADD FOREIGN KEY (school_id, subject_id) REFERENCES app.subjects (school_id, id);
ALTER TABLE app.exam_papers ADD FOREIGN KEY (school_id, room_id) REFERENCES app.rooms (school_id, id);
ALTER TABLE app.invigilations ADD FOREIGN KEY (school_id, paper_id) REFERENCES app.exam_papers (school_id, id);
ALTER TABLE app.invigilations ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.marks ADD FOREIGN KEY (school_id, paper_id) REFERENCES app.exam_papers (school_id, id);
ALTER TABLE app.marks ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.marks ADD FOREIGN KEY (school_id, entered_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.marks ADD FOREIGN KEY (school_id, verified_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.marks ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.report_cards ADD FOREIGN KEY (school_id, exam_id) REFERENCES app.exams (school_id, id);
ALTER TABLE app.report_cards ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.report_cards ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.report_cards ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.courses ADD FOREIGN KEY (school_id, assignment_id) REFERENCES app.teacher_assignments (school_id, id);
ALTER TABLE app.course_materials ADD FOREIGN KEY (school_id, course_id) REFERENCES app.courses (school_id, id);
ALTER TABLE app.course_materials ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.homework ADD FOREIGN KEY (school_id, course_id) REFERENCES app.courses (school_id, id);
ALTER TABLE app.homework_submissions ADD FOREIGN KEY (school_id, homework_id) REFERENCES app.homework (school_id, id);
ALTER TABLE app.homework_submissions ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.homework_submissions ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.questions ADD FOREIGN KEY (school_id, subject_id) REFERENCES app.subjects (school_id, id);
ALTER TABLE app.online_tests ADD FOREIGN KEY (school_id, course_id) REFERENCES app.courses (school_id, id);
ALTER TABLE app.online_test_questions ADD FOREIGN KEY (school_id, test_id) REFERENCES app.online_tests (school_id, id);
ALTER TABLE app.online_test_questions ADD FOREIGN KEY (school_id, question_id) REFERENCES app.questions (school_id, id);
ALTER TABLE app.test_attempts ADD FOREIGN KEY (school_id, test_id) REFERENCES app.online_tests (school_id, id);
ALTER TABLE app.test_attempts ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.live_classes ADD FOREIGN KEY (school_id, course_id) REFERENCES app.courses (school_id, id);
ALTER TABLE app.fee_plans ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.fee_plans ADD FOREIGN KEY (school_id, class_id) REFERENCES app.classes (school_id, id);
ALTER TABLE app.fee_plans ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.fee_plan_items ADD FOREIGN KEY (school_id, fee_plan_id) REFERENCES app.fee_plans (school_id, id);
ALTER TABLE app.fee_plan_items ADD FOREIGN KEY (school_id, fee_head_id) REFERENCES app.fee_heads (school_id, id);
ALTER TABLE app.student_fee_plans ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.student_fee_plans ADD FOREIGN KEY (school_id, fee_plan_id) REFERENCES app.fee_plans (school_id, id);
ALTER TABLE app.concessions ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.concessions ADD FOREIGN KEY (school_id, fee_head_id) REFERENCES app.fee_heads (school_id, id);
ALTER TABLE app.concessions ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.invoices ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.invoices ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.invoice_lines ADD FOREIGN KEY (school_id, invoice_id) REFERENCES app.invoices (school_id, id);
ALTER TABLE app.invoice_lines ADD FOREIGN KEY (school_id, fee_head_id) REFERENCES app.fee_heads (school_id, id);
ALTER TABLE app.payments ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.payments ADD FOREIGN KEY (school_id, received_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.payments ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.payment_allocations ADD FOREIGN KEY (school_id, payment_id) REFERENCES app.payments (school_id, id);
ALTER TABLE app.payment_allocations ADD FOREIGN KEY (school_id, invoice_id) REFERENCES app.invoices (school_id, id);
ALTER TABLE app.refunds ADD FOREIGN KEY (school_id, payment_id) REFERENCES app.payments (school_id, id);
ALTER TABLE app.refunds ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.refunds ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.accounts ADD FOREIGN KEY (school_id, parent_id) REFERENCES app.accounts (school_id, id);
ALTER TABLE app.journal_entries ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.journal_lines ADD FOREIGN KEY (school_id, entry_id) REFERENCES app.journal_entries (school_id, id);
ALTER TABLE app.journal_lines ADD FOREIGN KEY (school_id, account_id) REFERENCES app.accounts (school_id, id);
ALTER TABLE app.budgets ADD FOREIGN KEY (school_id, academic_year_id) REFERENCES app.academic_years (school_id, id);
ALTER TABLE app.budgets ADD FOREIGN KEY (school_id, account_id) REFERENCES app.accounts (school_id, id);
ALTER TABLE app.budgets ADD FOREIGN KEY (school_id, department_id) REFERENCES app.departments (school_id, id);
ALTER TABLE app.budgets ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.expenses ADD FOREIGN KEY (school_id, account_id) REFERENCES app.accounts (school_id, id);
ALTER TABLE app.expenses ADD FOREIGN KEY (school_id, vendor_id) REFERENCES app.vendors (school_id, id);
ALTER TABLE app.expenses ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.expenses ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.expenses ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.staff ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.staff ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.staff ADD FOREIGN KEY (school_id, department_id) REFERENCES app.departments (school_id, id);
ALTER TABLE app.staff_documents ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.staff_documents ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.job_openings ADD FOREIGN KEY (school_id, department_id) REFERENCES app.departments (school_id, id);
ALTER TABLE app.job_openings ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.job_applicants ADD FOREIGN KEY (school_id, opening_id) REFERENCES app.job_openings (school_id, id);
ALTER TABLE app.job_applicants ADD FOREIGN KEY (school_id, cv_file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.appraisals ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.appraisals ADD FOREIGN KEY (school_id, reviewer_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.trainings ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.salary_structures ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.salary_structure_items ADD FOREIGN KEY (school_id, structure_id) REFERENCES app.salary_structures (school_id, id);
ALTER TABLE app.salary_structure_items ADD FOREIGN KEY (school_id, component_id) REFERENCES app.salary_components (school_id, id);
ALTER TABLE app.payroll_runs ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.payslips ADD FOREIGN KEY (school_id, run_id) REFERENCES app.payroll_runs (school_id, id);
ALTER TABLE app.payslips ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.payslips ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.payslips ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.payslip_lines ADD FOREIGN KEY (school_id, payslip_id) REFERENCES app.payslips (school_id, id);
ALTER TABLE app.payslip_lines ADD FOREIGN KEY (school_id, component_id) REFERENCES app.salary_components (school_id, id);
ALTER TABLE app.staff_loans ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.announcements ADD FOREIGN KEY (school_id, created_by_user) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.announcements ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.announcement_receipts ADD FOREIGN KEY (school_id, announcement_id) REFERENCES app.announcements (school_id, id);
ALTER TABLE app.announcement_receipts ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.outbound_messages ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.conversations ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.conversation_members ADD FOREIGN KEY (school_id, conversation_id) REFERENCES app.conversations (school_id, id);
ALTER TABLE app.conversation_members ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.messages ADD FOREIGN KEY (school_id, conversation_id) REFERENCES app.conversations (school_id, id);
ALTER TABLE app.messages ADD FOREIGN KEY (school_id, sender_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.meeting_slots ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.meeting_slots ADD FOREIGN KEY (school_id, guardian_id) REFERENCES app.guardians (school_id, id);
ALTER TABLE app.meeting_slots ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.survey_responses ADD FOREIGN KEY (school_id, survey_id) REFERENCES app.surveys (school_id, id);
ALTER TABLE app.survey_responses ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.vehicles ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.routes ADD FOREIGN KEY (school_id, vehicle_id) REFERENCES app.vehicles (school_id, id);
ALTER TABLE app.routes ADD FOREIGN KEY (school_id, driver_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.route_stops ADD FOREIGN KEY (school_id, route_id) REFERENCES app.routes (school_id, id);
ALTER TABLE app.transport_allocations ADD FOREIGN KEY (school_id, enrollment_id) REFERENCES app.enrollments (school_id, id);
ALTER TABLE app.transport_allocations ADD FOREIGN KEY (school_id, stop_id) REFERENCES app.route_stops (school_id, id);
ALTER TABLE app.boarding_events ADD FOREIGN KEY (school_id, allocation_id) REFERENCES app.transport_allocations (school_id, id);
ALTER TABLE app.vehicle_logs ADD FOREIGN KEY (school_id, vehicle_id) REFERENCES app.vehicles (school_id, id);
ALTER TABLE app.book_copies ADD FOREIGN KEY (school_id, book_id) REFERENCES app.books (school_id, id);
ALTER TABLE app.book_copies ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.book_loans ADD FOREIGN KEY (school_id, copy_id) REFERENCES app.book_copies (school_id, id);
ALTER TABLE app.book_loans ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.book_loans ADD FOREIGN KEY (school_id, staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.book_reservations ADD FOREIGN KEY (school_id, book_id) REFERENCES app.books (school_id, id);
ALTER TABLE app.book_reservations ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.hostels ADD FOREIGN KEY (school_id, warden_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.hostels ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.hostel_beds ADD FOREIGN KEY (school_id, hostel_id) REFERENCES app.hostels (school_id, id);
ALTER TABLE app.hostel_allocations ADD FOREIGN KEY (school_id, bed_id) REFERENCES app.hostel_beds (school_id, id);
ALTER TABLE app.hostel_allocations ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.outpasses ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.outpasses ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.stores ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.stock_movements ADD FOREIGN KEY (school_id, store_id) REFERENCES app.stores (school_id, id);
ALTER TABLE app.stock_movements ADD FOREIGN KEY (school_id, item_id) REFERENCES app.items (school_id, id);
ALTER TABLE app.purchase_requests ADD FOREIGN KEY (school_id, requested_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.purchase_requests ADD FOREIGN KEY (school_id, approved_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.purchase_requests ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.purchase_orders ADD FOREIGN KEY (school_id, vendor_id) REFERENCES app.vendors (school_id, id);
ALTER TABLE app.purchase_orders ADD FOREIGN KEY (school_id, request_id) REFERENCES app.purchase_requests (school_id, id);
ALTER TABLE app.purchase_orders ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.assets ADD FOREIGN KEY (school_id, room_id) REFERENCES app.rooms (school_id, id);
ALTER TABLE app.assets ADD FOREIGN KEY (school_id, assigned_staff_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.assets ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.maintenance_requests ADD FOREIGN KEY (school_id, asset_id) REFERENCES app.assets (school_id, id);
ALTER TABLE app.maintenance_requests ADD FOREIGN KEY (school_id, room_id) REFERENCES app.rooms (school_id, id);
ALTER TABLE app.maintenance_requests ADD FOREIGN KEY (school_id, reported_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.health_profiles ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.immunizations ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.clinic_visits ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.clinic_visits ADD FOREIGN KEY (school_id, recorded_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.clinic_visits ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.counselling_notes ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.counselling_notes ADD FOREIGN KEY (school_id, counsellor_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.incidents ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.incidents ADD FOREIGN KEY (school_id, reported_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.incidents ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.disciplinary_actions ADD FOREIGN KEY (school_id, incident_id) REFERENCES app.incidents (school_id, id);
ALTER TABLE app.merit_points ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.merit_points ADD FOREIGN KEY (school_id, awarded_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.visitors ADD FOREIGN KEY (school_id, host_user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.visitors ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.gate_passes ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.gate_passes ADD FOREIGN KEY (school_id, guardian_id) REFERENCES app.guardians (school_id, id);
ALTER TABLE app.gate_passes ADD FOREIGN KEY (school_id, issued_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.gate_passes ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.complaints ADD FOREIGN KEY (school_id, raised_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.complaints ADD FOREIGN KEY (school_id, assigned_to) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.complaints ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.activities ADD FOREIGN KEY (school_id, coordinator_id) REFERENCES app.staff (school_id, id);
ALTER TABLE app.activities ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.activity_members ADD FOREIGN KEY (school_id, activity_id) REFERENCES app.activities (school_id, id);
ALTER TABLE app.activity_members ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.events ADD FOREIGN KEY (school_id, campus_id) REFERENCES app.campuses (school_id, id);
ALTER TABLE app.event_registrations ADD FOREIGN KEY (school_id, event_id) REFERENCES app.events (school_id, id);
ALTER TABLE app.event_registrations ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.event_registrations ADD FOREIGN KEY (school_id, consented_by) REFERENCES app.guardians (school_id, id);
ALTER TABLE app.wallets ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.wallet_transactions ADD FOREIGN KEY (school_id, wallet_id) REFERENCES app.wallets (school_id, id);
ALTER TABLE app.alumni ADD FOREIGN KEY (school_id, student_id) REFERENCES app.students (school_id, id);
ALTER TABLE app.donations ADD FOREIGN KEY (school_id, alumni_id) REFERENCES app.alumni (school_id, id);
ALTER TABLE app.approval_requests ADD FOREIGN KEY (school_id, requested_by) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.approval_steps ADD FOREIGN KEY (school_id, request_id) REFERENCES app.approval_requests (school_id, id);
ALTER TABLE app.approval_steps ADD FOREIGN KEY (school_id, approver_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.notifications ADD FOREIGN KEY (school_id, user_id) REFERENCES app.school_memberships (school_id, user_id);
ALTER TABLE app.import_jobs ADD FOREIGN KEY (school_id, file_id) REFERENCES app.files (school_id, id);
ALTER TABLE app.role_permissions ADD FOREIGN KEY (permission) REFERENCES platform.permissions (key);
ALTER TABLE app.sections ADD UNIQUE (school_id, id, campus_id);
ALTER TABLE app.enrollments ADD FOREIGN KEY (school_id, section_id, campus_id) REFERENCES app.sections (school_id, id, campus_id);

-- ===== Indexes =====
CREATE INDEX ON app.campuses (school_id, principal_id);
CREATE INDEX ON app.terms (school_id, academic_year_id);
CREATE INDEX ON app.holidays (school_id, academic_year_id);
CREATE INDEX ON app.holidays (school_id, campus_id);
CREATE INDEX ON app.user_campus_access (school_id, user_id);
CREATE INDEX ON app.user_campus_access (school_id, campus_id);
CREATE INDEX ON app.staff_campus_assignments (school_id, staff_id);
CREATE INDEX ON app.staff_campus_assignments (school_id, campus_id);
CREATE INDEX ON app.student_campus_transfers (school_id, student_id);
CREATE INDEX ON app.student_campus_transfers (school_id, from_campus_id);
CREATE INDEX ON app.student_campus_transfers (school_id, to_campus_id);
CREATE INDEX ON app.student_campus_transfers (school_id, from_section_id);
CREATE INDEX ON app.student_campus_transfers (school_id, to_section_id);
CREATE INDEX ON app.student_campus_transfers (school_id, requested_by);
CREATE INDEX ON app.student_campus_transfers (school_id, approved_by);
CREATE INDEX ON app.rooms (school_id, campus_id);
CREATE INDEX ON app.departments (school_id, head_user_id);
CREATE INDEX ON app.school_settings (school_id, campus_id);
CREATE INDEX ON app.number_sequences (school_id, campus_id);
CREATE INDEX ON app.role_permissions (school_id, role_id);
CREATE INDEX ON app.user_roles (school_id, user_id);
CREATE INDEX ON app.user_roles (school_id, role_id);
CREATE INDEX ON app.user_roles (school_id, campus_id);
CREATE INDEX ON app.user_roles (school_id, granted_by);
CREATE INDEX ON app.permission_overrides (school_id, user_id);
CREATE INDEX ON app.permission_overrides (school_id, campus_id);
CREATE INDEX ON app.permission_overrides (school_id, granted_by);
CREATE INDEX ON app.delegations (school_id, from_user_id);
CREATE INDEX ON app.delegations (school_id, to_user_id);
CREATE INDEX ON app.delegations (school_id, role_id);
CREATE INDEX ON app.files (school_id, uploaded_by);
CREATE INDEX ON app.enquiries (school_id, assigned_to);
CREATE INDEX ON app.enquiries (school_id, campus_id);
CREATE INDEX ON app.enquiry_followups (school_id, enquiry_id);
CREATE INDEX ON app.enquiry_followups (school_id, done_by);
CREATE INDEX ON app.applications (school_id, enquiry_id);
CREATE INDEX ON app.applications (school_id, academic_year_id);
CREATE INDEX ON app.applications (school_id, class_id);
CREATE INDEX ON app.applications (school_id, campus_id);
CREATE INDEX ON app.application_documents (school_id, application_id);
CREATE INDEX ON app.application_documents (school_id, file_id);
CREATE INDEX ON app.admission_tests (school_id, application_id);
CREATE INDEX ON app.students (school_id, user_id);
CREATE INDEX ON app.students (school_id, campus_id);
CREATE INDEX ON app.students (school_id, photo_file_id);
CREATE INDEX ON app.guardians (school_id, user_id);
CREATE INDEX ON app.student_guardians (school_id, student_id);
CREATE INDEX ON app.student_guardians (school_id, guardian_id);
CREATE INDEX ON app.student_documents (school_id, student_id);
CREATE INDEX ON app.student_documents (school_id, file_id);
CREATE INDEX ON app.student_consents (school_id, student_id);
CREATE INDEX ON app.student_consents (school_id, guardian_id);
CREATE INDEX ON app.certificates (school_id, student_id);
CREATE INDEX ON app.certificates (school_id, file_id);
CREATE INDEX ON app.sections (school_id, academic_year_id);
CREATE INDEX ON app.sections (school_id, class_id);
CREATE INDEX ON app.sections (school_id, campus_id);
CREATE INDEX ON app.sections (school_id, class_teacher_id);
CREATE INDEX ON app.sections (school_id, room_id);
CREATE INDEX ON app.subjects (school_id, department_id);
CREATE INDEX ON app.class_subjects (school_id, academic_year_id);
CREATE INDEX ON app.class_subjects (school_id, class_id);
CREATE INDEX ON app.class_subjects (school_id, subject_id);
CREATE INDEX ON app.enrollments (school_id, student_id);
CREATE INDEX ON app.enrollments (school_id, academic_year_id);
CREATE INDEX ON app.enrollments (school_id, section_id);
CREATE INDEX ON app.enrollments (school_id, campus_id);
CREATE INDEX ON app.student_subjects (school_id, enrollment_id);
CREATE INDEX ON app.student_subjects (school_id, subject_id);
CREATE INDEX ON app.teacher_assignments (school_id, staff_id);
CREATE INDEX ON app.teacher_assignments (school_id, section_id);
CREATE INDEX ON app.teacher_assignments (school_id, subject_id);
CREATE INDEX ON app.syllabus_units (school_id, class_subject_id);
CREATE INDEX ON app.lesson_plans (school_id, assignment_id);
CREATE INDEX ON app.lesson_plans (school_id, unit_id);
CREATE INDEX ON app.lesson_plans (school_id, approved_by);
CREATE INDEX ON app.calendar_events (school_id, campus_id);
CREATE INDEX ON app.periods (school_id, campus_id);
CREATE INDEX ON app.timetables (school_id, academic_year_id);
CREATE INDEX ON app.timetables (school_id, campus_id);
CREATE INDEX ON app.timetable_entries (school_id, timetable_id);
CREATE INDEX ON app.timetable_entries (school_id, section_id);
CREATE INDEX ON app.timetable_entries (school_id, period_id);
CREATE INDEX ON app.timetable_entries (school_id, subject_id);
CREATE INDEX ON app.timetable_entries (school_id, staff_id);
CREATE INDEX ON app.timetable_entries (school_id, room_id);
CREATE INDEX ON app.substitutions (school_id, entry_id);
CREATE INDEX ON app.substitutions (school_id, substitute_staff_id);
CREATE INDEX ON app.student_attendance (school_id, enrollment_id);
CREATE INDEX ON app.student_attendance (school_id, period_id);
CREATE INDEX ON app.student_attendance (school_id, marked_by);
CREATE INDEX ON app.student_attendance (school_id, campus_id);
CREATE INDEX ON app.staff_attendance (school_id, staff_id);
CREATE INDEX ON app.staff_attendance (school_id, campus_id);
CREATE INDEX ON app.attendance_devices (school_id, campus_id);
CREATE INDEX ON app.leave_requests (school_id, leave_type_id);
CREATE INDEX ON app.leave_requests (school_id, student_id);
CREATE INDEX ON app.leave_requests (school_id, staff_id);
CREATE INDEX ON app.leave_requests (school_id, decided_by);
CREATE INDEX ON app.leave_requests (school_id, campus_id);
CREATE INDEX ON app.leave_balances (school_id, staff_id);
CREATE INDEX ON app.leave_balances (school_id, leave_type_id);
CREATE INDEX ON app.grade_bands (school_id, scale_id);
CREATE INDEX ON app.exams (school_id, academic_year_id);
CREATE INDEX ON app.exams (school_id, term_id);
CREATE INDEX ON app.exams (school_id, scale_id);
CREATE INDEX ON app.exams (school_id, campus_id);
CREATE INDEX ON app.exam_papers (school_id, exam_id);
CREATE INDEX ON app.exam_papers (school_id, class_id);
CREATE INDEX ON app.exam_papers (school_id, subject_id);
CREATE INDEX ON app.exam_papers (school_id, room_id);
CREATE INDEX ON app.invigilations (school_id, paper_id);
CREATE INDEX ON app.invigilations (school_id, staff_id);
CREATE INDEX ON app.marks (school_id, paper_id);
CREATE INDEX ON app.marks (school_id, enrollment_id);
CREATE INDEX ON app.marks (school_id, entered_by);
CREATE INDEX ON app.marks (school_id, verified_by);
CREATE INDEX ON app.marks (school_id, campus_id);
CREATE INDEX ON app.report_cards (school_id, exam_id);
CREATE INDEX ON app.report_cards (school_id, enrollment_id);
CREATE INDEX ON app.report_cards (school_id, file_id);
CREATE INDEX ON app.report_cards (school_id, campus_id);
CREATE INDEX ON app.courses (school_id, assignment_id);
CREATE INDEX ON app.course_materials (school_id, course_id);
CREATE INDEX ON app.course_materials (school_id, file_id);
CREATE INDEX ON app.homework (school_id, course_id);
CREATE INDEX ON app.homework_submissions (school_id, homework_id);
CREATE INDEX ON app.homework_submissions (school_id, enrollment_id);
CREATE INDEX ON app.homework_submissions (school_id, file_id);
CREATE INDEX ON app.questions (school_id, subject_id);
CREATE INDEX ON app.online_tests (school_id, course_id);
CREATE INDEX ON app.online_test_questions (school_id, test_id);
CREATE INDEX ON app.online_test_questions (school_id, question_id);
CREATE INDEX ON app.test_attempts (school_id, test_id);
CREATE INDEX ON app.test_attempts (school_id, enrollment_id);
CREATE INDEX ON app.live_classes (school_id, course_id);
CREATE INDEX ON app.fee_plans (school_id, academic_year_id);
CREATE INDEX ON app.fee_plans (school_id, class_id);
CREATE INDEX ON app.fee_plans (school_id, campus_id);
CREATE INDEX ON app.fee_plan_items (school_id, fee_plan_id);
CREATE INDEX ON app.fee_plan_items (school_id, fee_head_id);
CREATE INDEX ON app.student_fee_plans (school_id, enrollment_id);
CREATE INDEX ON app.student_fee_plans (school_id, fee_plan_id);
CREATE INDEX ON app.concessions (school_id, student_id);
CREATE INDEX ON app.concessions (school_id, fee_head_id);
CREATE INDEX ON app.concessions (school_id, approved_by);
CREATE INDEX ON app.invoices (school_id, student_id);
CREATE INDEX ON app.invoices (school_id, campus_id);
CREATE INDEX ON app.invoice_lines (school_id, invoice_id);
CREATE INDEX ON app.invoice_lines (school_id, fee_head_id);
CREATE INDEX ON app.payments (school_id, student_id);
CREATE INDEX ON app.payments (school_id, received_by);
CREATE INDEX ON app.payments (school_id, campus_id);
CREATE INDEX ON app.payment_allocations (school_id, payment_id);
CREATE INDEX ON app.payment_allocations (school_id, invoice_id);
CREATE INDEX ON app.refunds (school_id, payment_id);
CREATE INDEX ON app.refunds (school_id, approved_by);
CREATE INDEX ON app.refunds (school_id, campus_id);
CREATE INDEX ON app.accounts (school_id, parent_id);
CREATE INDEX ON app.journal_entries (school_id, campus_id);
CREATE INDEX ON app.journal_lines (school_id, entry_id);
CREATE INDEX ON app.journal_lines (school_id, account_id);
CREATE INDEX ON app.budgets (school_id, academic_year_id);
CREATE INDEX ON app.budgets (school_id, account_id);
CREATE INDEX ON app.budgets (school_id, department_id);
CREATE INDEX ON app.budgets (school_id, campus_id);
CREATE INDEX ON app.expenses (school_id, account_id);
CREATE INDEX ON app.expenses (school_id, vendor_id);
CREATE INDEX ON app.expenses (school_id, approved_by);
CREATE INDEX ON app.expenses (school_id, file_id);
CREATE INDEX ON app.expenses (school_id, campus_id);
CREATE INDEX ON app.staff (school_id, user_id);
CREATE INDEX ON app.staff (school_id, campus_id);
CREATE INDEX ON app.staff (school_id, department_id);
CREATE INDEX ON app.staff_documents (school_id, staff_id);
CREATE INDEX ON app.staff_documents (school_id, file_id);
CREATE INDEX ON app.job_openings (school_id, department_id);
CREATE INDEX ON app.job_openings (school_id, campus_id);
CREATE INDEX ON app.job_applicants (school_id, opening_id);
CREATE INDEX ON app.job_applicants (school_id, cv_file_id);
CREATE INDEX ON app.appraisals (school_id, staff_id);
CREATE INDEX ON app.appraisals (school_id, reviewer_id);
CREATE INDEX ON app.trainings (school_id, staff_id);
CREATE INDEX ON app.salary_structures (school_id, staff_id);
CREATE INDEX ON app.salary_structure_items (school_id, structure_id);
CREATE INDEX ON app.salary_structure_items (school_id, component_id);
CREATE INDEX ON app.payroll_runs (school_id, approved_by);
CREATE INDEX ON app.payslips (school_id, run_id);
CREATE INDEX ON app.payslips (school_id, staff_id);
CREATE INDEX ON app.payslips (school_id, file_id);
CREATE INDEX ON app.payslips (school_id, campus_id);
CREATE INDEX ON app.payslip_lines (school_id, payslip_id);
CREATE INDEX ON app.payslip_lines (school_id, component_id);
CREATE INDEX ON app.staff_loans (school_id, staff_id);
CREATE INDEX ON app.announcements (school_id, created_by_user);
CREATE INDEX ON app.announcements (school_id, campus_id);
CREATE INDEX ON app.announcement_receipts (school_id, announcement_id);
CREATE INDEX ON app.announcement_receipts (school_id, user_id);
CREATE INDEX ON app.outbound_messages (school_id, user_id);
CREATE INDEX ON app.conversations (school_id, student_id);
CREATE INDEX ON app.conversation_members (school_id, conversation_id);
CREATE INDEX ON app.conversation_members (school_id, user_id);
CREATE INDEX ON app.messages (school_id, conversation_id);
CREATE INDEX ON app.messages (school_id, sender_id);
CREATE INDEX ON app.meeting_slots (school_id, staff_id);
CREATE INDEX ON app.meeting_slots (school_id, guardian_id);
CREATE INDEX ON app.meeting_slots (school_id, student_id);
CREATE INDEX ON app.survey_responses (school_id, survey_id);
CREATE INDEX ON app.survey_responses (school_id, user_id);
CREATE INDEX ON app.vehicles (school_id, campus_id);
CREATE INDEX ON app.routes (school_id, vehicle_id);
CREATE INDEX ON app.routes (school_id, driver_id);
CREATE INDEX ON app.route_stops (school_id, route_id);
CREATE INDEX ON app.transport_allocations (school_id, enrollment_id);
CREATE INDEX ON app.transport_allocations (school_id, stop_id);
CREATE INDEX ON app.boarding_events (school_id, allocation_id);
CREATE INDEX ON app.vehicle_logs (school_id, vehicle_id);
CREATE INDEX ON app.book_copies (school_id, book_id);
CREATE INDEX ON app.book_copies (school_id, campus_id);
CREATE INDEX ON app.book_loans (school_id, copy_id);
CREATE INDEX ON app.book_loans (school_id, student_id);
CREATE INDEX ON app.book_loans (school_id, staff_id);
CREATE INDEX ON app.book_reservations (school_id, book_id);
CREATE INDEX ON app.book_reservations (school_id, user_id);
CREATE INDEX ON app.hostels (school_id, warden_id);
CREATE INDEX ON app.hostels (school_id, campus_id);
CREATE INDEX ON app.hostel_beds (school_id, hostel_id);
CREATE INDEX ON app.hostel_allocations (school_id, bed_id);
CREATE INDEX ON app.hostel_allocations (school_id, student_id);
CREATE INDEX ON app.outpasses (school_id, student_id);
CREATE INDEX ON app.outpasses (school_id, approved_by);
CREATE INDEX ON app.stores (school_id, campus_id);
CREATE INDEX ON app.stock_movements (school_id, store_id);
CREATE INDEX ON app.stock_movements (school_id, item_id);
CREATE INDEX ON app.purchase_requests (school_id, requested_by);
CREATE INDEX ON app.purchase_requests (school_id, approved_by);
CREATE INDEX ON app.purchase_requests (school_id, campus_id);
CREATE INDEX ON app.purchase_orders (school_id, vendor_id);
CREATE INDEX ON app.purchase_orders (school_id, request_id);
CREATE INDEX ON app.purchase_orders (school_id, campus_id);
CREATE INDEX ON app.assets (school_id, room_id);
CREATE INDEX ON app.assets (school_id, assigned_staff_id);
CREATE INDEX ON app.assets (school_id, campus_id);
CREATE INDEX ON app.maintenance_requests (school_id, asset_id);
CREATE INDEX ON app.maintenance_requests (school_id, room_id);
CREATE INDEX ON app.maintenance_requests (school_id, reported_by);
CREATE INDEX ON app.health_profiles (school_id, student_id);
CREATE INDEX ON app.immunizations (school_id, student_id);
CREATE INDEX ON app.clinic_visits (school_id, student_id);
CREATE INDEX ON app.clinic_visits (school_id, recorded_by);
CREATE INDEX ON app.clinic_visits (school_id, campus_id);
CREATE INDEX ON app.counselling_notes (school_id, student_id);
CREATE INDEX ON app.counselling_notes (school_id, counsellor_id);
CREATE INDEX ON app.incidents (school_id, student_id);
CREATE INDEX ON app.incidents (school_id, reported_by);
CREATE INDEX ON app.incidents (school_id, campus_id);
CREATE INDEX ON app.disciplinary_actions (school_id, incident_id);
CREATE INDEX ON app.merit_points (school_id, student_id);
CREATE INDEX ON app.merit_points (school_id, awarded_by);
CREATE INDEX ON app.visitors (school_id, host_user_id);
CREATE INDEX ON app.visitors (school_id, campus_id);
CREATE INDEX ON app.gate_passes (school_id, student_id);
CREATE INDEX ON app.gate_passes (school_id, guardian_id);
CREATE INDEX ON app.gate_passes (school_id, issued_by);
CREATE INDEX ON app.gate_passes (school_id, campus_id);
CREATE INDEX ON app.complaints (school_id, raised_by);
CREATE INDEX ON app.complaints (school_id, assigned_to);
CREATE INDEX ON app.complaints (school_id, campus_id);
CREATE INDEX ON app.activities (school_id, coordinator_id);
CREATE INDEX ON app.activities (school_id, campus_id);
CREATE INDEX ON app.activity_members (school_id, activity_id);
CREATE INDEX ON app.activity_members (school_id, student_id);
CREATE INDEX ON app.events (school_id, campus_id);
CREATE INDEX ON app.event_registrations (school_id, event_id);
CREATE INDEX ON app.event_registrations (school_id, student_id);
CREATE INDEX ON app.event_registrations (school_id, consented_by);
CREATE INDEX ON app.wallets (school_id, student_id);
CREATE INDEX ON app.wallet_transactions (school_id, wallet_id);
CREATE INDEX ON app.alumni (school_id, student_id);
CREATE INDEX ON app.donations (school_id, alumni_id);
CREATE INDEX ON app.approval_requests (school_id, requested_by);
CREATE INDEX ON app.approval_steps (school_id, request_id);
CREATE INDEX ON app.approval_steps (school_id, approver_id);
CREATE INDEX ON app.notifications (school_id, user_id);
CREATE INDEX ON app.import_jobs (school_id, file_id);
CREATE UNIQUE INDEX one_main_campus ON app.campuses (school_id) WHERE is_main;

-- ===== Posted journal entries are immutable and must balance =====
CREATE FUNCTION app.guard_journal() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE e uuid; s uuid; r record;
BEGIN
  IF TG_TABLE_NAME = 'journal_entries' THEN
    IF OLD.posted_at IS NOT NULL THEN RAISE EXCEPTION 'posted entry is immutable'; END IF;
    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
    IF NEW.posted_at IS NOT NULL THEN
      SELECT sum(debit) d, sum(credit) c INTO r FROM app.journal_lines WHERE school_id = NEW.school_id AND entry_id = NEW.id;
      IF r.d IS NULL OR r.d <> r.c THEN RAISE EXCEPTION 'entry does not balance'; END IF;
    END IF;
    RETURN NEW;
  END IF;
  IF TG_OP <> 'INSERT' THEN
    PERFORM 1 FROM app.journal_entries WHERE school_id = OLD.school_id AND id = OLD.entry_id AND posted_at IS NOT NULL;
    IF FOUND THEN RAISE EXCEPTION 'posted entry is immutable'; END IF;
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  PERFORM 1 FROM app.journal_entries WHERE school_id = NEW.school_id AND id = NEW.entry_id AND posted_at IS NOT NULL;
  IF FOUND THEN RAISE EXCEPTION 'posted entry is immutable'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER guard BEFORE UPDATE OR DELETE ON app.journal_entries FOR EACH ROW EXECUTE FUNCTION app.guard_journal();
CREATE TRIGGER guard BEFORE INSERT OR UPDATE OR DELETE ON app.journal_lines FOR EACH ROW EXECUTE FUNCTION app.guard_journal();

CREATE FUNCTION app.touch() RETURNS trigger LANGUAGE plpgsql AS
$$ BEGIN NEW.updated_at := now(); RETURN NEW; END $$;
DO $$ DECLARE r record; BEGIN
  FOR r IN SELECT c.relname FROM pg_class c JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'updated_at'
           WHERE c.relnamespace = 'app'::regnamespace AND c.relkind IN ('r','p') AND NOT c.relispartition LOOP
    EXECUTE format('CREATE TRIGGER touch BEFORE UPDATE ON app.%I FOR EACH ROW EXECUTE FUNCTION app.touch()', r.relname);
  END LOOP;
END $$;

-- ===== Row-level security =====
-- The API runs, inside EVERY transaction:
--   SELECT set_config('app.school_id', $1, true), set_config('app.user_id', $2, true);
CREATE FUNCTION app.current_school() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT nullif(current_setting('app.school_id', true), '')::uuid $$;
CREATE FUNCTION app.current_user_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT nullif(current_setting('app.user_id', true), '')::uuid $$;

-- Branch scope. The API also sets app.campus_scope per transaction:
--   'all' (school-wide access) or a comma-separated list of campus UUIDs. Missing = no branch rows (fail closed).
CREATE FUNCTION app.campus_allowed(c uuid) RETURNS boolean LANGUAGE sql STABLE AS $$
  SELECT CASE
    WHEN nullif(current_setting('app.campus_scope', true), '') = 'all' THEN true
    WHEN nullif(current_setting('app.campus_scope', true), '') IS NULL THEN false
    ELSE c = ANY (string_to_array(current_setting('app.campus_scope', true), ',')::uuid[]) END $$;

-- Copy the branch from the enrolment so it can never disagree with it.
CREATE FUNCTION app.set_campus_from_enrollment() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  SELECT e.campus_id INTO NEW.campus_id FROM app.enrollments e WHERE e.school_id = NEW.school_id AND e.id = NEW.enrollment_id;
  RETURN NEW;
END $$;
CREATE TRIGGER set_campus BEFORE INSERT ON app.student_attendance FOR EACH ROW EXECUTE FUNCTION app.set_campus_from_enrollment();
CREATE TRIGGER set_campus BEFORE INSERT ON app.marks FOR EACH ROW EXECUTE FUNCTION app.set_campus_from_enrollment();
CREATE TRIGGER set_campus BEFORE INSERT ON app.report_cards FOR EACH ROW EXECUTE FUNCTION app.set_campus_from_enrollment();

CREATE ROLE school_app NOLOGIN NOSUPERUSER NOBYPASSRLS;    -- the API
CREATE ROLE school_auth NOLOGIN NOSUPERUSER NOBYPASSRLS;   -- sign-in and account service only

DO $$ DECLARE r record; BEGIN
  FOR r IN SELECT c.relname FROM pg_class c
           WHERE c.relnamespace = 'app'::regnamespace AND c.relkind IN ('r','p') LOOP
    EXECUTE format('ALTER TABLE app.%I ENABLE ROW LEVEL SECURITY', r.relname);
    EXECUTE format('ALTER TABLE app.%I FORCE ROW LEVEL SECURITY', r.relname);
    EXECUTE format('CREATE POLICY school_isolation ON app.%I TO school_app
      USING (school_id = app.current_school()) WITH CHECK (school_id = app.current_school())', r.relname);
  END LOOP;
END $$;

-- Branch restriction: ANDed with school isolation. Rows with campus_id NULL are school-wide.
DO $$ DECLARE r record; BEGIN
  FOR r IN SELECT c.relname FROM pg_class c JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'campus_id' AND NOT a.attisdropped
           WHERE c.relnamespace = 'app'::regnamespace AND c.relkind IN ('r','p')
             AND c.relname NOT IN ('user_roles','user_campus_access','permission_overrides') LOOP
    EXECUTE format('CREATE POLICY branch_scope ON app.%I AS RESTRICTIVE TO school_app
      USING (campus_id IS NULL OR app.campus_allowed(campus_id))', r.relname);
  END LOOP;
END $$;
CREATE POLICY branch_scope ON app.campuses AS RESTRICTIVE TO school_app USING (app.campus_allowed(id));

ALTER TABLE platform.schools ENABLE ROW LEVEL SECURITY;
CREATE POLICY own_school ON platform.schools FOR SELECT TO school_app USING (id = app.current_school());
CREATE POLICY auth_read ON platform.schools FOR SELECT TO school_auth USING (true);
ALTER TABLE platform.subscriptions ENABLE ROW LEVEL SECURITY;
CREATE POLICY own_school ON platform.subscriptions FOR SELECT TO school_app USING (school_id = app.current_school());
ALTER TABLE platform.users ENABLE ROW LEVEL SECURITY;
CREATE POLICY visible_users ON platform.users FOR SELECT TO school_app USING (
  id = app.current_user_id() OR EXISTS (SELECT 1 FROM app.school_memberships m
    WHERE m.user_id = users.id AND m.school_id = app.current_school()));
CREATE POLICY auth_all ON platform.users TO school_auth USING (true) WITH CHECK (true);
CREATE POLICY auth_read ON app.school_memberships FOR SELECT TO school_auth USING (true);

-- ===== Grants =====
GRANT USAGE ON SCHEMA app, platform TO school_app, school_auth;
DO $$ DECLARE r record; BEGIN   -- parents only: partitions are never queried directly
  FOR r IN SELECT c.relname FROM pg_class c
           WHERE c.relnamespace = 'app'::regnamespace AND c.relkind IN ('r','p') AND NOT c.relispartition LOOP
    EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON app.%I TO school_app', r.relname);
  END LOOP;
END $$;
REVOKE UPDATE, DELETE ON app.audit_logs FROM school_app;
-- Only the account service may link a global user to a school.
REVOKE INSERT, UPDATE ON app.school_memberships FROM school_app;
GRANT UPDATE (status, permissions_version) ON app.school_memberships TO school_app;
GRANT SELECT ON platform.permissions, platform.role_templates, platform.role_template_permissions, platform.sod_rules, platform.default_policies TO school_app;
CREATE POLICY auth_add ON app.school_memberships FOR INSERT TO school_auth WITH CHECK (school_id = app.current_school());
GRANT USAGE ON SCHEMA app TO school_auth;
GRANT INSERT ON app.school_memberships TO school_auth;
GRANT SELECT ON platform.schools, platform.subscriptions, platform.plans TO school_app;
GRANT SELECT (id, email, phone, full_name, is_active) ON platform.users TO school_app;
GRANT SELECT, INSERT, UPDATE ON platform.users TO school_auth;
GRANT SELECT, INSERT, UPDATE, DELETE ON platform.refresh_tokens TO school_auth;
GRANT SELECT ON platform.schools, app.school_memberships TO school_auth;

-- ===== Provision roles, permissions and default policies for the current school =====
CREATE FUNCTION app.provision_access() RETURNS void LANGUAGE plpgsql AS $$
DECLARE s uuid := app.current_school();
BEGIN
  IF s IS NULL THEN RAISE EXCEPTION 'no school context'; END IF;
  INSERT INTO app.roles (school_id, name, description, is_system, template_key)
    SELECT s, t.name, t.description, true, t.key FROM platform.role_templates t
    ON CONFLICT (school_id, name) DO NOTHING;
  INSERT INTO app.role_permissions (school_id, role_id, permission, scope)
    SELECT s, r.id, p.permission_key, p.scope FROM platform.role_template_permissions p
    JOIN app.roles r ON r.school_id = s AND r.template_key = p.role_key
    ON CONFLICT (school_id, role_id, permission) DO NOTHING;
  INSERT INTO app.access_policies (school_id, name, description, permission_pattern, effect, priority, condition, parameters, is_locked, default_key)
    SELECT s, d.name, d.description, d.permission_pattern, d.effect, d.priority, d.condition, d.parameters, d.is_locked, d.key
    FROM platform.default_policies d ON CONFLICT (school_id, name) DO NOTHING;
END $$;

-- ===== Branch reporting views (security_invoker keeps RLS and branch scope in force) =====
CREATE VIEW app.v_branch_billing WITH (security_invoker = true) AS
  SELECT school_id, campus_id, date_trunc('month', issued_on)::date AS month, count(*) AS invoices, sum(total) AS billed
  FROM app.invoices GROUP BY school_id, campus_id, date_trunc('month', issued_on);
CREATE VIEW app.v_branch_collections WITH (security_invoker = true) AS
  SELECT school_id, campus_id, paid_at::date AS day, count(*) AS payments, sum(amount) AS collected
  FROM app.payments WHERE status = 'confirmed' GROUP BY school_id, campus_id, paid_at::date;
CREATE VIEW app.v_branch_attendance WITH (security_invoker = true) AS
  SELECT school_id, campus_id, on_date, count(*) FILTER (WHERE status IN ('present','late','half_day')) AS present,
         count(*) FILTER (WHERE status = 'absent') AS absent, count(*) AS marked
  FROM app.student_attendance GROUP BY school_id, campus_id, on_date;
CREATE VIEW app.v_branch_enrolment WITH (security_invoker = true) AS
  SELECT school_id, campus_id, academic_year_id, count(*) AS students FROM app.enrollments WHERE status = 'active'
  GROUP BY school_id, campus_id, academic_year_id;
GRANT SELECT ON app.v_branch_billing, app.v_branch_collections, app.v_branch_attendance, app.v_branch_enrolment TO school_app;
COMMIT;
