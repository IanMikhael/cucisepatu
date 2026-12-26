-- MyKicksBuddy | Fixed monthly payroll | Stage 1
-- MySQL 8.0.30. Apply once to the existing development database.
-- Back up first. MySQL DDL commits implicitly.
-- No existing user, salary history, order, attendance or payroll is deleted.
-- Existing cashier accounts remain usable with NULL until the Owner sets a salary.
USE mykicksbuddy_db;

ALTER TABLE users
    ADD COLUMN monthly_salary BIGINT UNSIGNED NULL COMMENT 'Fixed gross/net monthly salary in whole IDR, cashier accounts only',
    ADD CONSTRAINT ck_users_cashier_monthly_salary CHECK (
        monthly_salary IS NULL OR
        (role = 'kasir' AND monthly_salary BETWEEN 1 AND 9999999999)
    );
