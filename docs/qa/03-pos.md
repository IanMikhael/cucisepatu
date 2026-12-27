# QA Report - Point of Sale (POS)

## Test Information

- Module: Point of Sale (POS)
- Branch: qa/integration-testing
- Baseline commit: e840db2
- Testing date: 2026-12-26
- Environment: Local Development
- Method: Manual functional and integration testing
- Design reference: Figma K3, K3a, K3b, K4 and K4p

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| Service Image Integration | 9 | 9 | 0 |
| K3 - New Transaction | 18 | 18 | 0 |
| K4 - Transaction and Receipt | 16 | 16 | 0 |
| K3a - Customer Registration | 5 | 5 | 0 |
| K3b - Duplicate Customer | 6 | 6 | 0 |
| Deferred Payment and Integration | 8 | 8 | 0 |
| **Total** | **62** | **62** | **0** |

Success rate: 100%

The total includes manual regression checks after implementation changes.

## Service Image Integration

- [x] TC-POS-01 - Owner service edit action works.
- [x] TC-POS-02 - Service image upload works.
- [x] TC-POS-03 - Service image is saved.
- [x] TC-POS-04 - Service image appears in Owner service list.
- [x] TC-POS-05 - Same image appears in POS.
- [x] TC-POS-06 - Updated image appears in POS after reload.
- [x] TC-POS-07 - Editing without a new image preserves existing image.
- [x] TC-POS-08 - Inactive services are excluded from POS.
- [x] TC-POS-09 - Application build succeeds.

## K3 - New Transaction

- [x] TC-POS-10 - UI matches Figma K3.
- [x] TC-POS-11 - Service images are displayed dynamically.
- [x] TC-POS-12 - Service name, price and estimate match database.
- [x] TC-POS-13 - Increase quantity works.
- [x] TC-POS-14 - Decrease quantity works.
- [x] TC-POS-15 - Negative quantity is prevented.
- [x] TC-POS-16 - Transaction summary updates dynamically.
- [x] TC-POS-17 - Shoe description is optional.
- [x] TC-POS-18 - Customer search works.
- [x] TC-POS-19 - Customer registration works.
- [x] TC-POS-20 - Duplicate phone registration is prevented.
- [x] TC-POS-21 - Insufficient cash payment is rejected.
- [x] TC-POS-22 - Cash change is calculated correctly.
- [x] TC-POS-23 - Manual QRIS confirmation works.
- [x] TC-POS-24 - Transaction without customer is rejected.
- [x] TC-POS-25 - Transaction without service is rejected.
- [x] TC-POS-26 - Valid transaction is saved.
- [x] TC-POS-27 - Application build succeeds.

## K4 - Transaction and Receipt

- [x] TC-POS-28 - UI matches Figma K4.
- [x] TC-POS-29 - Transaction success notification appears.
- [x] TC-POS-30 - Receipt number is generated automatically.
- [x] TC-POS-31 - Transaction date and time are correct.
- [x] TC-POS-32 - Customer and cashier identities are correct.
- [x] TC-POS-33 - Service details and quantities are correct.
- [x] TC-POS-34 - Shoe description is correct.
- [x] TC-POS-35 - Transaction total is correct.
- [x] TC-POS-36 - Cash received and change are correct.
- [x] TC-POS-37 - Payment method and status are correct.
- [x] TC-POS-38 - Print receipt button works.
- [x] TC-POS-39 - Receipt print content matches transaction.
- [x] TC-POS-40 - New transaction button works.
- [x] TC-POS-41 - Order list button works.
- [x] TC-POS-42 - Receipt refresh does not duplicate transaction.
- [x] TC-POS-43 - Receipt can be found in Customer Portal.

## K3a - Customer Registration

- [x] TC-POS-44 - Registration modal matches Figma K3a.
- [x] TC-POS-45 - Registration with name and phone works.
- [x] TC-POS-46 - Registration with email works.
- [x] TC-POS-47 - Registration without email works.
- [x] TC-POS-48 - Invalid email is rejected.

## K3b - Duplicate Customer

- [x] TC-POS-49 - Registered phone number is detected.
- [x] TC-POS-50 - Phone with spaces or hyphens is detected.
- [x] TC-POS-51 - Existing customer identity and registration date appear.
- [x] TC-POS-52 - Edit data action works.
- [x] TC-POS-53 - Use existing customer action works.
- [x] TC-POS-54 - Normal duplicate registration does not create another account.

## Deferred Payment and Integration

- [x] TC-POS-55 - Unpaid transaction is saved successfully.
- [x] TC-POS-56 - Previous 15-minute countdown is removed.
- [x] TC-POS-57 - Receipt displays payment-before-pickup information.
- [x] TC-POS-58 - Unpaid order does not automatically expire.
- [x] TC-POS-59 - Order list navigation works.
- [x] TC-POS-60 - Customer payment status is consistent across portal pages.
- [x] TC-POS-61 - Paid transactions and receipt printing remain functional.
- [x] TC-POS-62 - Application build succeeds.

## Additional Database Verification

Test transaction ID: 19

- Order status: diterima
- Payment status: belum_bayar
- Payment expires at: NULL
- Result: PASS

Existing transaction records were preserved.

## Agreed Payment Policy

- Payment methods: Cash and static store QRIS.
- Manual QRIS confirmation without a payment gateway.
- Payment may be completed before customer collection.
- No automatic 15-minute cancellation.
- Deferred payment confirmation and enforcement of paid-before-completed
  status are planned for Module 4 - Order Management.

## Conclusion

All 62 manual checks were reported as passed.
The additional database verification also passed.

Results apply to Local Development QA.
Physical printer compatibility and production readiness require separate validation.

Status: PASSED - Local QA