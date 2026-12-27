# QA Report - Order Management

## Test Information

- Module: Order Management
- Branch: qa/integration-testing
- Baseline commit: 4e0ef6c
- Testing date: 2026-12-26
- Environment: Local Development
- Roles: Admin (Owner) and Cashier
- Method: Manual functional, integration and regression testing
- Design reference: Figma AK5, K5, AK6, AK6b and AK6c

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| AK5/K5 - Order List | 23 | 23 | 0 |
| AK6 - Order Detail | 10 | 10 | 0 |
| AK6b - Unpaid Orders | 6 | 6 | 0 |
| AK6c - Payment Confirmation | 12 | 12 | 0 |
| Regression and Integration | 8 | 8 | 0 |
| Tracking and Authentication Retest | 13 | 13 | 0 |
| **Total** | **72** | **72** | **0** |

Success rate after retesting: 100%.

## AK5/K5 - Order List

- [x] TC-ORD-01 - UI matches Figma AK5/K5.
- [x] TC-ORD-02 - All eight table columns are displayed.
- [x] TC-ORD-03 - Transaction data matches database.
- [x] TC-ORD-04 - Order and payment badges are accurate.
- [x] TC-ORD-05 - Receipt number search works.
- [x] TC-ORD-06 - Customer name search works.
- [x] TC-ORD-07 - All orders filter works.
- [x] TC-ORD-08 - Received status filter works.
- [x] TC-ORD-09 - Washing status filter works.
- [x] TC-ORD-10 - Ready for collection filter works.
- [x] TC-ORD-11 - Completed status filter works.
- [x] TC-ORD-12 - Search and status filters work together.
- [x] TC-ORD-13 - Empty search result is handled.
- [x] TC-ORD-14 - Clear search works.
- [x] TC-ORD-15 - Order count is displayed dynamically.
- [x] TC-ORD-16 - Pagination works.
- [x] TC-ORD-17 - Pagination preserves search and filters.
- [x] TC-ORD-18 - New transaction button works.
- [x] TC-ORD-19 - Order detail link works.
- [x] TC-ORD-20 - Owner order list works.
- [x] TC-ORD-21 - Cashier order list works.
- [x] TC-ORD-22 - Owner and cashier dashboards remain functional.
- [x] TC-ORD-23 - Application build succeeds.

## AK6 - Order Detail

- [x] TC-ORD-24 - UI matches Figma AK6.
- [x] TC-ORD-25 - Customer and staff identities are dynamic.
- [x] TC-ORD-26 - Service details and totals are accurate.
- [x] TC-ORD-27 - Order status history is displayed.
- [x] TC-ORD-28 - Status timestamps and staff identities are recorded.
- [x] TC-ORD-29 - Status update notes are saved.
- [x] TC-ORD-30 - Received to washing transition works.
- [x] TC-ORD-31 - Washing to ready for collection transition works.
- [x] TC-ORD-32 - Paid orders can be completed.
- [x] TC-ORD-33 - Completed orders cannot revert to previous statuses.

## AK6b - Unpaid Orders

- [x] TC-ORD-34 - Unpaid payment badge is accurate.
- [x] TC-ORD-35 - Unpaid orders can progress to washing.
- [x] TC-ORD-36 - Unpaid orders can progress to ready for collection.
- [x] TC-ORD-37 - Completed status is locked before payment.
- [x] TC-ORD-38 - Unpaid payment warning is displayed.
- [x] TC-ORD-39 - Payment confirmation button is available.

## AK6c - Payment Confirmation

- [x] TC-ORD-40 - Payment modal matches Figma AK6c.
- [x] TC-ORD-41 - Outstanding amount matches transaction.
- [x] TC-ORD-42 - Insufficient cash payment is rejected.
- [x] TC-ORD-43 - Cash change is calculated correctly.
- [x] TC-ORD-44 - Cash payment confirmation works.
- [x] TC-ORD-45 - QRIS payment confirmation works.
- [x] TC-ORD-46 - Unconfirmed QRIS settlement is rejected.
- [x] TC-ORD-47 - Payment does not create another order or receipt.
- [x] TC-ORD-48 - Payment does not automatically advance order status.
- [x] TC-ORD-49 - Completed status is unlocked after payment.
- [x] TC-ORD-50 - Confirmation timestamp and staff identity are recorded.
- [x] TC-ORD-51 - Already paid transactions cannot be confirmed twice.

## Regression and Integration

- [x] TC-ORD-52 - Receipt reprint opens print preview.
- [x] TC-ORD-53 - Receipt reflects latest payment status.
- [x] TC-ORD-54 - Order list reflects latest order status.
- [x] TC-ORD-55 - Customer Portal reflects latest order status.
- [x] TC-ORD-56 - Dashboard statistics reflect database changes.
- [x] TC-ORD-57 - Owner and cashier actions work according to permissions.
- [x] TC-ORD-58 - Search, filtering and pagination remain functional.
- [x] TC-ORD-59 - Application build succeeds.

## Tracking and Authentication Retest

- [x] TC-ORD-60 - Received to washing transition persists.
- [x] TC-ORD-61 - Customer tracking displays washing status.
- [x] TC-ORD-62 - Washing to ready for collection transition persists.
- [x] TC-ORD-63 - Customer tracking displays ready for collection status.
- [x] TC-ORD-64 - Deferred payment confirmation succeeds.
- [x] TC-ORD-65 - Ready for collection to completed transition persists.
- [x] TC-ORD-66 - Customer tracking displays completed status.
- [x] TC-ORD-67 - Completed orders appear in customer history.
- [x] TC-ORD-68 - Washing status update preserves staff session.
- [x] TC-ORD-69 - Ready for collection update preserves staff session.
- [x] TC-ORD-70 - Completed status update preserves staff session.
- [x] TC-ORD-71 - Direct washing to completed transition for paid orders works.
- [x] TC-ORD-72 - Cashier regression testing succeeds.

## Verification Evidence

- Order ID 8, MKB-TEST-002:
  - Washing to ready for collection transition confirmed.
  - Status update success notification displayed.
  - Status history records Owner identity and timestamp.
  - QA note: QA-SIAP-008.
- Order IDs 19 and 20:
  - Completed and paid statuses verified in database.
  - Actual status transitions are preserved in history.
  - Skipped stages are not assigned fabricated timestamps.

## Agreed Business Rules

- Order status and payment status are independent.
- Unpaid orders may proceed through operational stages.
- Orders must be paid before being completed.
- Cash and static store QRIS are supported.
- QRIS confirmation is performed manually by staff.
- Deferred payments have no automatic 15-minute expiry.
- Customers see updated order data after refreshing their portal.
- Completed orders cannot return to earlier operational stages.

## Issue Retest

An intermittent login redirect and tracking discrepancy were
reported during initial manual testing.

The reported issues were not reproduced after restarting the
application and repeating tests against matching order records.

No additional application code changes were required during retesting.
The original cause of the intermittent redirect was not established.

## Conclusion

All 72 manual checks were reported as passed after retesting.

The results apply to Local Development QA.
Production security, concurrent requests and physical printer
compatibility require separate validation.

Status: PASSED - Local QA