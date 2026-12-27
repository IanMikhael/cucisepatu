-- MyKicksBuddy | Fixed monthly payroll - Stage 2
-- MySQL 8.0.30. Apply once after 001_payroll.sql and 002_cashier_fixed_salary.sql.
-- Back up first. MySQL DDL commits implicitly.
-- Keep all legacy payroll, attendance, assignment and user data unchanged.
USE mykicksbuddy_db;

CREATE TABLE cashier_payrolls (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    cashier_id BIGINT UNSIGNED NOT NULL,
    cashier_name_snapshot VARCHAR(150) NOT NULL,
    period_year SMALLINT UNSIGNED NOT NULL,
    period_month TINYINT UNSIGNED NOT NULL,
    salary_amount BIGINT UNSIGNED NOT NULL,
    status ENUM('unpaid','paid') NOT NULL DEFAULT 'unpaid',
    created_by BIGINT UNSIGNED NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    payment_method ENUM('tunai','transfer_bank') NULL,
    payment_date DATE NULL,
    payment_destination_masked VARCHAR(150) NULL,
    payment_proof_path VARCHAR(500) NULL,
    paid_by BIGINT UNSIGNED NULL,
    paid_at DATETIME NULL,
    is_simulation TINYINT(1) NOT NULL DEFAULT 0,
    UNIQUE KEY uq_cashier_payroll_period (cashier_id, period_year, period_month),
    KEY ix_cashier_payroll_period_status (period_year, period_month, status),
    CONSTRAINT fk_fixed_payroll_cashier FOREIGN KEY (cashier_id) REFERENCES users(id),
    CONSTRAINT fk_fixed_payroll_creator FOREIGN KEY (created_by) REFERENCES users(id),
    CONSTRAINT fk_fixed_payroll_payer FOREIGN KEY (paid_by) REFERENCES users(id),
    CONSTRAINT ck_fixed_payroll_period CHECK (period_year BETWEEN 2000 AND 9999 AND period_month BETWEEN 1 AND 12),
    CONSTRAINT ck_fixed_payroll_amount CHECK (salary_amount BETWEEN 1 AND 9999999999),
    CONSTRAINT ck_fixed_payroll_simulation CHECK (is_simulation IN (0,1)),
    CONSTRAINT ck_fixed_payroll_payment CHECK (
        (status = 'unpaid' AND payment_method IS NULL AND payment_date IS NULL
          AND payment_destination_masked IS NULL AND payment_proof_path IS NULL
          AND paid_by IS NULL AND paid_at IS NULL AND is_simulation = 0)
        OR
        (status = 'paid' AND payment_method IS NOT NULL AND payment_date IS NOT NULL
          AND paid_by IS NOT NULL AND paid_at IS NOT NULL
          AND ((payment_method = 'tunai' AND payment_destination_masked IS NULL)
            OR (payment_method = 'transfer_bank' AND payment_destination_masked IS NOT NULL)))
    )
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
