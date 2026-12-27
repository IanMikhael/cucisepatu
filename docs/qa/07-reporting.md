# QA Report - Transaction Reporting

## Test Information

- Module: Transaction Reporting
- Branch: qa/integration-testing
- Baseline commit: 9ad00dd
- Testing date: 2026-12-26
- Environment: Local Development
- Design reference: Figma A4 and A4p
- Method: Manual functional, integration and regression testing

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| A4 - User Interface | 5 | 5 | 0 |
| A4 - Period Filters | 6 | 6 | 0 |
| A4 - Data Accuracy and Integration | 12 | 12 | 0 |
| A4p - Export Modal | 6 | 6 | 0 |
| A4p - Report Section Selection | 7 | 7 | 0 |
| A4p - PDF Export | 6 | 6 | 0 |
| A4p - Excel Export | 6 | 6 | 0 |
| A4p - Security and Regression | 3 | 3 | 0 |
| **Total** | **51** | **51** | **0** |

Success rate: 100%

## A4 - User Interface

- [x] TC-RPT-01 - UI matches Figma A4.
- [x] TC-RPT-02 - Reports sidebar is active.
- [x] TC-RPT-03 - Four KPI cards are displayed correctly.
- [x] TC-RPT-04 - Three recap tables match the prototype.
- [x] TC-RPT-05 - Report download button is available.

## A4 - Period Filters

- [x] TC-RPT-06 - Daily filter works.
- [x] TC-RPT-07 - Weekly filter works.
- [x] TC-RPT-08 - Monthly filter works.
- [x] TC-RPT-09 - Custom date range works.
- [x] TC-RPT-10 - Invalid date range is rejected.
- [x] TC-RPT-11 - Empty reporting period is handled correctly.

## A4 - Data Accuracy and Integration

- [x] TC-RPT-12 - Paid transaction count matches database.
- [x] TC-RPT-13 - Revenue matches database.
- [x] TC-RPT-14 - Average transaction value is calculated correctly.
- [x] TC-RPT-15 - Unpaid count and amount are accurate.
- [x] TC-RPT-16 - Unpaid orders are excluded from revenue.
- [x] TC-RPT-17 - Deferred payment belongs to its settlement period.
- [x] TC-RPT-18 - Service recap matches transaction data.
- [x] TC-RPT-19 - Cash and QRIS recap is accurate.
- [x] TC-RPT-20 - Cashier recap matches database.
- [x] TC-RPT-21 - Owner dashboard revenue matches the report.
- [x] TC-RPT-22 - Cashier cannot access reports.
- [x] TC-RPT-23 - Application build succeeds.

## A4p - Export Modal

- [x] TC-RPT-24 - Modal matches Figma A4p.
- [x] TC-RPT-25 - Report period matches selected filter.
- [x] TC-RPT-26 - Report preview is displayed correctly.
- [x] TC-RPT-27 - Owner identity is displayed dynamically.
- [x] TC-RPT-28 - PDF and Excel format selections work.
- [x] TC-RPT-29 - Cancel and Close buttons work.

## A4p - Report Section Selection

- [x] TC-RPT-30 - Period summary can be selected.
- [x] TC-RPT-31 - Service recap can be selected.
- [x] TC-RPT-32 - Payment recap can be selected.
- [x] TC-RPT-33 - Cashier recap can be selected.
- [x] TC-RPT-34 - Full transaction appendix can be selected.
- [x] TC-RPT-35 - Preview updates according to selected sections.
- [x] TC-RPT-36 - Export without selected sections is rejected.

## A4p - PDF Export

- [x] TC-RPT-37 - PDF download succeeds.
- [x] TC-RPT-38 - PDF file opens correctly.
- [x] TC-RPT-39 - PDF matches selected period and sections.
- [x] TC-RPT-40 - PDF amounts and counts match A4.
- [x] TC-RPT-41 - Appendix contains all applicable transactions.
- [x] TC-RPT-42 - PDF content is readable and not clipped.

## A4p - Excel Export

- [x] TC-RPT-43 - XLSX download succeeds.
- [x] TC-RPT-44 - File opens in Microsoft Excel without errors.
- [x] TC-RPT-45 - Worksheets match selected sections.
- [x] TC-RPT-46 - Monetary values support numeric SUM calculations.
- [x] TC-RPT-47 - Excel data matches A4.
- [x] TC-RPT-48 - Empty period export works.

## Security and Regression

- [x] TC-RPT-49 - Cashier cannot access report export.
- [x] TC-RPT-50 - Export does not modify transaction data.
- [x] TC-RPT-51 - Owner dashboard remains functional.

## Reporting Business Rules

- Revenue is recognized based on payments.paid_at.
- Only confirmed paid orders contribute to revenue.
- Deferred payments are recognized in their settlement period.
- Unpaid orders are reported separately.
- An order is counted once in the paid transaction summary.
- An order may contain multiple services.
- Historical service subtotals are preserved.
- PDF and Excel use the same reporting data rules.
- Owner dashboard revenue follows the same recognition basis.

## Conclusion

All 51 manual checks were reported as passed.

Results apply to the Local Development environment.
Production readiness, concurrent access and large-volume export
performance require separate validation.

Status: PASSED - Local QA