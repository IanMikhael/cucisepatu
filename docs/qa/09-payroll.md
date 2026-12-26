# QA Report - Fixed Monthly Payroll

## Test Information

- Module: Fixed Monthly Payroll
- Branch: qa/integration-testing
- Baseline commit: a6fe964
- Testing date: 2026-12-27
- Environment: Local Development
- Roles: Admin (Owner) and Cashier
- Design reference: Figma A5, A6, A8 and A8a
- Method: Manual functional, integration and regression testing

## Agreed Business Rules

- Payroll recipients are sourced from cashier accounts.
- Salary is a fixed monthly amount.
- Attendance does not affect salary.
- Incentives, bonuses, allowances, overtime and deductions
  are excluded from the new payroll workflow.
- Payroll uses an immutable salary snapshot for each period.
- A cashier may have only one fixed payroll per month.
- Payment methods are cash and bank transfer.
- Payments are recorded manually by the Owner.
- Salary slips and payroll recaps are available as PDF.
- Previous payroll management routes are disabled.
- Historical payroll data is preserved.

## Database Migrations

- 002_cashier_fixed_salary.sql
- 003_fixed_cashier_payrolls.sql

Both migrations were successfully applied to the local database.

## Test Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| Cashier Salary Integration | 17 | 17 | 0 |
| Fixed Payroll Backend and A8 | 13 | 13 | 0 |
| Payment Modal and Salary Slip | 21 | 21 | 0 |
| Payroll Recap and Final Regression | 17 | 17 | 0 |
| **Total verified** | **68** | **68** | **0** |

## Stage 1 - Cashier Salary Integration

- [x] TC-PAY-01 - Monthly salary column is displayed.
- [x] TC-PAY-02 - Create cashier form includes salary.
- [x] TC-PAY-03 - Edit cashier form includes salary.
- [x] TC-PAY-04 - Unconfigured salary is indicated.
- [x] TC-PAY-05 - Salary uses IDR display format.
- [x] TC-PAY-06 - Cashier creation with salary succeeds.
- [x] TC-PAY-07 - Monthly salary can be updated.
- [x] TC-PAY-08 - Salary persists after refresh.
- [x] TC-PAY-09 - Empty salary is rejected.
- [x] TC-PAY-10 - Zero and negative salary are rejected.
- [x] TC-PAY-11 - Fractional salary is rejected.
- [x] TC-PAY-12 - Cashier login remains functional.
- [x] TC-PAY-13 - Account activation toggle remains functional.
- [x] TC-PAY-14 - Password reset remains functional.
- [x] TC-PAY-15 - Cashier cannot access account management.
- [x] TC-PAY-16 - Previous transaction history is preserved.
- [x] TC-PAY-17 - Application build succeeds.

## Stage 2 - Fixed Payroll Backend and A8

- [x] TC-PAY-18 - Fixed payroll database table is available.
- [x] TC-PAY-19 - Four payroll summary cards are displayed.
- [x] TC-PAY-20 - Cashier names and salaries match stored data.
- [x] TC-PAY-21 - Payroll processing creates unpaid records.
- [x] TC-PAY-22 - Period totals match recorded salaries.
- [x] TC-PAY-23 - All status filter works.
- [x] TC-PAY-24 - Unpaid status filter works.
- [x] TC-PAY-25 - Paid status filter works.
- [x] TC-PAY-26 - Refresh does not duplicate payroll records.
- [x] TC-PAY-27 - Period selection works.
- [x] TC-PAY-28 - Salary changes preserve existing snapshots.
- [x] TC-PAY-29 - Cashier cannot access payroll.
- [x] TC-PAY-30 - POS and cashier account management remain functional.

## Stage 3 - Payment Modal and Salary Slip

- [x] TC-PAY-31 - Payment modal opens.
- [x] TC-PAY-32 - Modal matches revised A8a design.
- [x] TC-PAY-33 - Employee identity, period and salary are correct.
- [x] TC-PAY-34 - Cancel and close do not change payment status.
- [x] TC-PAY-35 - Cash payment hides bank fields.
- [x] TC-PAY-36 - Bank transfer displays bank fields.
- [x] TC-PAY-37 - Future payment dates are rejected.
- [x] TC-PAY-38 - Payment without confirmation is rejected.
- [x] TC-PAY-39 - Cash payment succeeds.
- [x] TC-PAY-40 - Bank transfer recording succeeds.
- [x] TC-PAY-41 - Destination bank account is masked.
- [x] TC-PAY-42 - Valid payment proof can be stored and downloaded.
- [x] TC-PAY-43 - Invalid and oversized payment proofs are rejected.
- [x] TC-PAY-44 - Repeated payment is rejected.
- [x] TC-PAY-45 - Payroll statistics reflect payments.
- [x] TC-PAY-46 - Slip action appears after payment.
- [x] TC-PAY-47 - Salary slip PDF can be downloaded and opened.
- [x] TC-PAY-48 - Slip data matches payment records.
- [x] TC-PAY-49 - Slip excludes obsolete payroll components.
- [x] TC-PAY-50 - Cashier cannot access payments or slips.
- [x] TC-PAY-51 - Application build succeeds.

## Stage 4 - Payroll Recap and Final Regression

- [x] TC-PAY-52 - Download recap button is available.
- [x] TC-PAY-53 - Recap PDF can be downloaded and opened.
- [x] TC-PAY-54 - Report period matches selected period.
- [x] TC-PAY-55 - Owner identity and generation time are correct.
- [x] TC-PAY-56 - Summary amounts match stored records.
- [x] TC-PAY-57 - Cashier and payment information are correct.
- [x] TC-PAY-58 - All status recap filter works.
- [x] TC-PAY-59 - Paid recap filter works.
- [x] TC-PAY-60 - Unpaid recap filter works.
- [x] TC-PAY-61 - Empty period export works.
- [x] TC-PAY-62 - PDF layout is readable and not clipped.
- [x] TC-PAY-63 - Export does not modify payroll data.
- [x] TC-PAY-64 - Cashier cannot export payroll reports.
- [x] TC-PAY-65 - Salary slips and payment details remain functional.
- [x] TC-PAY-66 - Previous payroll management routes are unavailable.
- [x] TC-PAY-67 - POS, Owner dashboard and cashier management work.
- [x] TC-PAY-68 - Application build succeeds.

## Database Verification

Test period: December 2026

| Cashier | Fixed Monthly Salary |
|---|---:|
| Kasir 1 | IDR 2,000,000 |
| QA Kasir | IDR 2,500,000 |
| Total | IDR 4,500,000 |

Two unique payroll records were observed after processing.

Payments using cash and bank transfer were subsequently
reported as successful during local simulation testing.

Historical payroll records were not deleted.

## Test Limitations

- Results represent reported manual Local Development QA.
- Concurrent processing and payment requests require separate
  production-oriented validation.
- The inactive cashier exclusion scenario was not separately
  confirmed during local payroll processing.
- Historical payroll records are retained for archival purposes.
- Current-period payments in Development are explicitly
  recorded as simulations.
- The application does not transfer money automatically.

## Conclusion

All 68 reported or observed checks passed.

The fixed monthly payroll workflow replaces the previous
attendance-based and incentive-based payroll workflow
in the active application.

Status: PASSED - Local QA