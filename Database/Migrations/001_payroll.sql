-- MyKicksBuddy | feat/payroll
-- Migration 001: payroll foundation, MySQL 8.0.30
-- Prerequisites: Database/schema.sql already applied; payrolls is empty;
-- no objects introduced below exist yet; backup verified.
-- Execute exactly once. MySQL DDL commits implicitly; stop at the first error.
-- This migration neither inserts sample financial data nor deletes existing data.

USE mykicksbuddy_db;

-- 1. Employee master; login is optional for operational technicians.
CREATE TABLE employees (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    user_id BIGINT UNSIGNED NULL,
    employee_code VARCHAR(30) NOT NULL,
    full_name VARCHAR(150) NOT NULL,
    job_title VARCHAR(100) NOT NULL,
    phone VARCHAR(20) NULL,
    hire_date DATE NULL,
    base_salary DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    meal_rate_per_day DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    monthly_transport_allowance DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_by BIGINT UNSIGNED NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uq_employees_code (employee_code),
    UNIQUE KEY uq_employees_user (user_id),
    CONSTRAINT fk_employees_user FOREIGN KEY (user_id) REFERENCES users(id),
    CONSTRAINT fk_employees_creator FOREIGN KEY (created_by) REFERENCES users(id),
    CONSTRAINT ck_employees_amounts CHECK (
        base_salary >= 0 AND meal_rate_per_day >= 0
        AND monthly_transport_allowance >= 0
    )
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 2. Monthly attendance recap, not a daily clock-in system.
-- 'paid_sick_days' represents the paid short-term sick leave category.
-- Other legally required sick-pay arrangements need separate reviewed rules.
CREATE TABLE employee_attendances (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    employee_id BIGINT UNSIGNED NOT NULL,
    period_year SMALLINT UNSIGNED NOT NULL,
    period_month TINYINT UNSIGNED NOT NULL,
    scheduled_days TINYINT UNSIGNED NOT NULL,
    present_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    paid_sick_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    paid_permission_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    paid_leave_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    unpaid_permission_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    unpaid_absence_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    notes VARCHAR(500) NULL,
    created_by BIGINT UNSIGNED NOT NULL,
    updated_by BIGINT UNSIGNED NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uq_attendance_employee_period (employee_id, period_year, period_month),
    CONSTRAINT fk_attendances_employee FOREIGN KEY (employee_id) REFERENCES employees(id),
    CONSTRAINT fk_attendances_creator FOREIGN KEY (created_by) REFERENCES users(id),
    CONSTRAINT fk_attendances_updater FOREIGN KEY (updated_by) REFERENCES users(id),
    CONSTRAINT ck_attendance_month CHECK (period_month BETWEEN 1 AND 12),
    CONSTRAINT ck_attendance_year CHECK (period_year BETWEEN 2000 AND 9999),
    CONSTRAINT ck_attendance_scheduled CHECK (scheduled_days BETWEEN 1 AND 31),
    CONSTRAINT ck_attendance_sum CHECK (
        present_days + paid_sick_days + paid_permission_days + paid_leave_days
        + unpaid_permission_days + unpaid_absence_days = scheduled_days
    )
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 3. Historical per-service incentive rates.
-- New rates are effective-dated; application resolves latest effective_from
-- <= completed date and snapshots rate when work is validated.
CREATE TABLE service_incentive_rates (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    service_id BIGINT UNSIGNED NOT NULL,
    incentive_amount DECIMAL(12,2) NOT NULL,
    effective_from DATE NOT NULL,
    created_by BIGINT UNSIGNED NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_service_incentive_effective (service_id, effective_from),
    CONSTRAINT fk_incentive_service FOREIGN KEY (service_id) REFERENCES services(id),
    CONSTRAINT fk_incentive_creator FOREIGN KEY (created_by) REFERENCES users(id),
    CONSTRAINT ck_service_incentive_amount CHECK (incentive_amount >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 4. Extend original payrolls (confirmed empty before migration).
-- Keep legacy user_id for staff with a login; employee_id is the actual subject.
-- Existing base_salary, bonus, deduction, total_paid, payment_date,
-- notes and created_by columns remain. total_paid = money actually recorded
-- as paid; net_pay = calculated amount due.
ALTER TABLE payrolls
    MODIFY COLUMN user_id BIGINT UNSIGNED NULL,
    ADD COLUMN employee_id BIGINT UNSIGNED NOT NULL AFTER user_id,
    ADD COLUMN attendance_id BIGINT UNSIGNED NOT NULL AFTER employee_id,
    ADD COLUMN employee_name_snapshot VARCHAR(150) NOT NULL DEFAULT '' AFTER attendance_id,
    ADD COLUMN employee_code_snapshot VARCHAR(30) NOT NULL DEFAULT '' AFTER employee_name_snapshot,
    ADD COLUMN job_title_snapshot VARCHAR(100) NOT NULL DEFAULT '' AFTER employee_code_snapshot,
    ADD COLUMN scheduled_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN present_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN paid_sick_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN paid_permission_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN paid_leave_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN unpaid_permission_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN unpaid_absence_days TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN meal_rate_per_day DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN meal_allowance DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN transport_allowance DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN incentive DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN overtime_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN absence_deduction DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN gross_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN net_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    ADD COLUMN status ENUM('draft','approved','paid') NOT NULL DEFAULT 'draft',
    ADD COLUMN approved_by BIGINT UNSIGNED NULL,
    ADD COLUMN approved_at DATETIME NULL,
    ADD COLUMN payment_method ENUM('tunai','transfer_bank') NULL,
    ADD COLUMN payment_destination_masked VARCHAR(150) NULL,
    ADD COLUMN payment_proof_path VARCHAR(500) NULL,
    ADD COLUMN paid_by BIGINT UNSIGNED NULL,
    ADD COLUMN updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    ADD UNIQUE KEY uq_payroll_employee_period (employee_id, period_year, period_month),
    ADD KEY ix_payroll_period_status (period_year, period_month, status),
    ADD CONSTRAINT fk_payroll_employee_master FOREIGN KEY (employee_id) REFERENCES employees(id),
    ADD CONSTRAINT fk_payroll_attendance FOREIGN KEY (attendance_id) REFERENCES employee_attendances(id),
    ADD CONSTRAINT fk_payroll_approver FOREIGN KEY (approved_by) REFERENCES users(id),
    ADD CONSTRAINT fk_payroll_payer FOREIGN KEY (paid_by) REFERENCES users(id),
    ADD CONSTRAINT ck_payroll_month CHECK (period_month BETWEEN 1 AND 12),
    ADD CONSTRAINT ck_payroll_year CHECK (period_year BETWEEN 2000 AND 9999),
    ADD CONSTRAINT ck_payroll_attendance_snapshot CHECK (
        scheduled_days BETWEEN 1 AND 31 AND
        present_days + paid_sick_days + paid_permission_days + paid_leave_days
        + unpaid_permission_days + unpaid_absence_days = scheduled_days
    ),
    ADD CONSTRAINT ck_payroll_amounts CHECK (
        base_salary >= 0 AND meal_rate_per_day >= 0 AND meal_allowance >= 0
        AND transport_allowance >= 0 AND incentive >= 0 AND bonus >= 0
        AND overtime_pay >= 0 AND absence_deduction >= 0 AND deduction >= 0
        AND gross_pay >= 0 AND net_pay >= 0 AND total_paid >= 0
    ),
    ADD CONSTRAINT ck_payroll_calculation CHECK (
        gross_pay = base_salary + meal_allowance + transport_allowance + incentive + bonus + overtime_pay
        AND net_pay = gross_pay - absence_deduction - deduction
    ),
    ADD CONSTRAINT ck_payroll_approval CHECK (
        (status = 'draft' AND approved_by IS NULL AND approved_at IS NULL)
        OR (status IN ('approved','paid') AND approved_by IS NOT NULL AND approved_at IS NOT NULL)
    ),
    ADD CONSTRAINT ck_payroll_paid CHECK (
        (status = 'paid' AND payment_date IS NOT NULL AND payment_method IS NOT NULL
            AND paid_by IS NOT NULL AND total_paid = net_pay)
        OR (status IN ('draft','approved') AND payment_date IS NULL
            AND payment_method IS NULL AND paid_by IS NULL AND total_paid = 0)
    );

-- 5. Work assignment: one technician credit per POS service row in V1.
-- Do not derive the technician from orders.handled_by (cashier).
-- The application must verify order status, completion timestamp, assigned
-- quantity <= original order_items.qty, and approval by an admin.
-- Validated quantity and incentive rate are locked in the payroll snapshot.
CREATE TABLE employee_work_assignments (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    order_item_id BIGINT UNSIGNED NOT NULL,
    employee_id BIGINT UNSIGNED NOT NULL,
    status ENUM('assigned','validated','void') NOT NULL DEFAULT 'assigned',
    incentive_rate_id BIGINT UNSIGNED NULL,
    credited_qty INT UNSIGNED NULL,
    unit_incentive_snapshot DECIMAL(12,2) NULL,
    completed_at DATETIME NULL,
    validated_at DATETIME NULL,
    validated_by BIGINT UNSIGNED NULL,
    payroll_id BIGINT UNSIGNED NULL,
    notes VARCHAR(500) NULL,
    assigned_by BIGINT UNSIGNED NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uq_work_order_item (order_item_id),
    KEY ix_work_employee_completion (employee_id, completed_at, status),
    KEY ix_work_payroll (payroll_id),
    CONSTRAINT fk_work_order_item FOREIGN KEY (order_item_id) REFERENCES order_items(id),
    CONSTRAINT fk_work_employee FOREIGN KEY (employee_id) REFERENCES employees(id),
    CONSTRAINT fk_work_rate FOREIGN KEY (incentive_rate_id) REFERENCES service_incentive_rates(id),
    CONSTRAINT fk_work_assigner FOREIGN KEY (assigned_by) REFERENCES users(id),
    CONSTRAINT fk_work_validator FOREIGN KEY (validated_by) REFERENCES users(id),
    CONSTRAINT fk_work_payroll FOREIGN KEY (payroll_id) REFERENCES payrolls(id),
    CONSTRAINT ck_work_validated CHECK (
        status <> 'validated' OR (
            incentive_rate_id IS NOT NULL AND credited_qty IS NOT NULL AND credited_qty > 0
            AND unit_incentive_snapshot IS NOT NULL AND unit_incentive_snapshot >= 0
            AND completed_at IS NOT NULL AND validated_at IS NOT NULL AND validated_by IS NOT NULL
        )
    ),
    CONSTRAINT ck_work_payroll CHECK (payroll_id IS NULL OR status = 'validated')
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- 6. Itemized snapshot for slips and manual additions/deductions.
-- Summary and details must be saved together in an application transaction.
CREATE TABLE payroll_details (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    payroll_id BIGINT UNSIGNED NOT NULL,
    component_code VARCHAR(50) NOT NULL,
    component_label VARCHAR(150) NOT NULL,
    direction ENUM('earning','deduction') NOT NULL,
    quantity DECIMAL(12,3) NULL,
    unit_amount DECIMAL(12,2) NULL,
    amount DECIMAL(12,2) NOT NULL,
    notes VARCHAR(500) NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    KEY ix_payroll_details_payroll (payroll_id),
    CONSTRAINT fk_payroll_details_header FOREIGN KEY (payroll_id) REFERENCES payrolls(id),
    CONSTRAINT ck_payroll_details_amount CHECK (
        amount >= 0 AND (quantity IS NULL OR quantity >= 0)
        AND (unit_amount IS NULL OR unit_amount >= 0)
    )
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Post-migration read-only checks.
SHOW TABLES;
SELECT
    (SELECT COUNT(*) FROM users) AS total_users,
    (SELECT COUNT(*) FROM orders) AS total_orders,
    (SELECT COUNT(*) FROM order_items) AS total_order_items,
    (SELECT COUNT(*) FROM payrolls) AS total_payrolls;
