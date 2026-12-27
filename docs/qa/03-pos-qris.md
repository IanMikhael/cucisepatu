# QA Report - POS QRIS Enhancement

## Test Information

- Branch: qa/integration-testing
- Baseline commit: 193a9d7
- Testing date: 2026-12-26
- Environment: Local Development
- Design reference: Figma AK3c and AK4q
- Roles: Admin (Owner) and Cashier
- Method: Manual functional and regression testing

## Test Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| QRIS Payment Modal | 5 | 5 | 0 |
| Payment Confirmation | 4 | 4 | 0 |
| QRIS Receipt | 6 | 6 | 0 |
| Regression and Integration | 5 | 5 | 0 |
| **Total** | **20** | **20** | **0** |

Success rate: 100%

## QRIS Payment Modal

- [x] TC-QRIS-01 - QRIS payment modal opens correctly.
- [x] TC-QRIS-02 - UI matches Figma AK3c.
- [x] TC-QRIS-03 - Customer name is displayed dynamically.
- [x] TC-QRIS-04 - Payment total matches selected services and quantities.
- [x] TC-QRIS-05 - Closing the modal does not create a transaction.

## Payment Confirmation

- [x] TC-QRIS-06 - Paid transaction is saved successfully.
- [x] TC-QRIS-07 - Deferred payment transaction is saved successfully.
- [x] TC-QRIS-08 - Unpaid orders have no countdown.
- [x] TC-QRIS-09 - Repeated clicks do not create duplicate transactions.

## QRIS Receipt

- [x] TC-QRIS-10 - Receipt matches Figma AK4q.
- [x] TC-QRIS-11 - QRIS Toko payment method is displayed.
- [x] TC-QRIS-12 - Payment amount matches transaction.
- [x] TC-QRIS-13 - Paid status is displayed correctly.
- [x] TC-QRIS-14 - Cash change is not displayed for QRIS.
- [x] TC-QRIS-15 - Receipt print preview works.

## Regression and Integration

- [x] TC-QRIS-16 - Owner POS works correctly.
- [x] TC-QRIS-17 - Cashier POS works correctly.
- [x] TC-QRIS-18 - Cash payment remains functional.
- [x] TC-QRIS-19 - Customer Portal payment status is consistent.
- [x] TC-QRIS-20 - Application build succeeds.

## Conclusion

All 20 manual checks were reported as passed.

Payment uses store QRIS with manual staff confirmation,
without a payment gateway or automatic payment expiry.

Results apply to Local Development QA.

Live merchant QRIS settlement, physical printer compatibility,
concurrent requests and production readiness require separate validation.

Status: PASSED - Local QA