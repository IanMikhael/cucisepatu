# QA Report - Customer Portal

## Test Information

- Module: Customer Portal
- Branch: qa/integration-testing
- Baseline commit: 466a4bb
- Testing date: 2026-12-26
- Environment: Local Development
- Testing method: Manual functional and integration testing
- Design reference: Figma CD1-CD5

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| CD1 - Order Lookup | 7 | 7 | 0 |
| CD2 - Customer Home | 9 | 9 | 0 |
| CD3 - Order Detail | 12 | 12 | 0 |
| CD4 - Order History | 8 | 8 | 0 |
| CD5 - Digital Receipt | 9 | 9 | 0 |
| Security and Integration | 8 | 8 | 0 |
| **Total** | **53** | **53** | **0** |

Success rate: 100%

## CD1 - Order Lookup

- [x] TC-CP-01 - UI matches Figma CD1.
- [x] TC-CP-02 - Valid receipt and phone number grant access.
- [x] TC-CP-03 - Incorrect phone number is rejected.
- [x] TC-CP-04 - Unknown receipt number is rejected.
- [x] TC-CP-05 - Empty receipt number triggers validation.
- [x] TC-CP-06 - Empty phone number triggers validation.
- [x] TC-CP-07 - Mismatched customer credentials are rejected.

## CD2 - Customer Home

- [x] TC-CP-08 - UI matches Figma CD2.
- [x] TC-CP-09 - Customer identity is displayed dynamically.
- [x] TC-CP-10 - Active orders belong to the current customer.
- [x] TC-CP-11 - Order timeline matches database status.
- [x] TC-CP-12 - Order and payment badges are accurate.
- [x] TC-CP-13 - Order detail button works.
- [x] TC-CP-14 - Receipt button works.
- [x] TC-CP-15 - Recent order history is displayed.
- [x] TC-CP-16 - View all orders link works.

## CD3 - Order Detail

- [x] TC-CP-17 - UI matches Figma CD3.
- [x] TC-CP-18 - Receipt, transaction date and cashier are accurate.
- [x] TC-CP-19 - Received status timeline is correct.
- [x] TC-CP-20 - Washing status timeline is correct.
- [x] TC-CP-21 - Ready for collection timeline is correct.
- [x] TC-CP-22 - Completed status timeline is correct.
- [x] TC-CP-23 - Service details, quantity, notes and total are accurate.
- [x] TC-CP-24 - Payment method and paid status are correct.
- [x] TC-CP-25 - Unpaid status is correct.
- [x] TC-CP-26 - Collection estimate and available timestamps are correct.
- [x] TC-CP-27 - Receipt button works.
- [x] TC-CP-28 - Back to home link works.

## CD4 - Order History

- [x] TC-CP-29 - UI matches Figma CD4.
- [x] TC-CP-30 - All orders filter works.
- [x] TC-CP-31 - Active orders filter works.
- [x] TC-CP-32 - Completed orders filter works.
- [x] TC-CP-33 - Order history data is accurate.
- [x] TC-CP-34 - Order detail link works.
- [x] TC-CP-35 - Other customer orders are not displayed.
- [x] TC-CP-36 - Empty order history state works.

## CD5 - Digital Receipt

- [x] TC-CP-37 - UI matches Figma CD5.
- [x] TC-CP-38 - Customer, cashier and receipt identities are accurate.
- [x] TC-CP-39 - Service details, quantity and total are accurate.
- [x] TC-CP-40 - Payment method and status are accurate.
- [x] TC-CP-41 - Collection estimate matches available data.
- [x] TC-CP-42 - PDF download works.
- [x] TC-CP-43 - PDF opens and contains accurate transaction data.
- [x] TC-CP-44 - Back to order status link works.
- [x] TC-CP-45 - Back to home button works.

## Security and Integration

- [x] TC-CP-46 - Customer home requires a valid session.
- [x] TC-CP-47 - Order history requires a valid session.
- [x] TC-CP-48 - Cross-customer order access is rejected.
- [x] TC-CP-49 - Cross-customer receipt access is rejected.
- [x] TC-CP-50 - Logout terminates customer session.
- [x] TC-CP-51 - Customer pages require verification after logout.
- [x] TC-CP-52 - Mobile responsive layout works.
- [x] TC-CP-53 - Application build succeeds.

## Conclusion

All 53 manually executed test cases were reported as passed.
No application code changes were required during this QA cycle.

The results apply to the local Development environment.
Production readiness and production security require separate validation.

Status: PASSED - Local QA