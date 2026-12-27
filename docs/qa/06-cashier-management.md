# QA Report - Cashier Account Management

## Test Information

- Module: Cashier Account Management
- Branch: qa/integration-testing
- Baseline commit: 94d9d69
- Testing date: 2026-12-26
- Environment: Local Development
- Roles: Admin (Owner) and Cashier
- Design reference: Figma A5 and A6
- Method: Manual functional, integration and regression testing

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| A5 - Cashier Account List | 13 | 13 | 0 |
| A6 - Add and Edit Account | 10 | 10 | 0 |
| Input Validation | 6 | 6 | 0 |
| Authentication and Authorization | 7 | 7 | 0 |
| Password Reset | 7 | 7 | 0 |
| Account Status and Integration | 9 | 9 | 0 |
| **Total** | **52** | **52** | **0** |

Success rate: 100%.

## A5 - Cashier Account List

- [x] TC-CASH-01 - Cashier management menu works.
- [x] TC-CASH-02 - UI matches Figma A5.
- [x] TC-CASH-03 - Add cashier button is available.
- [x] TC-CASH-04 - Account preservation notice is displayed.
- [x] TC-CASH-05 - All six table columns are displayed.
- [x] TC-CASH-06 - Only cashier accounts are listed.
- [x] TC-CASH-07 - Account identity matches database.
- [x] TC-CASH-08 - Seven-day transaction count is dynamic.
- [x] TC-CASH-09 - Active and inactive switches match Figma.
- [x] TC-CASH-10 - Account counters are dynamic.
- [x] TC-CASH-11 - Edit cashier action works.
- [x] TC-CASH-12 - Password reset action works.
- [x] TC-CASH-13 - Cashier cannot access account management.

## A6 - Add and Edit Account

- [x] TC-CASH-14 - Form matches Figma A6.
- [x] TC-CASH-15 - Add and edit titles are displayed correctly.
- [x] TC-CASH-16 - New cashier account is created.
- [x] TC-CASH-17 - New account appears in cashier list.
- [x] TC-CASH-18 - Cashier role is fixed.
- [x] TC-CASH-19 - Name, email and phone can be updated.
- [x] TC-CASH-20 - Account status switch works.
- [x] TC-CASH-21 - Cancel action works.
- [x] TC-CASH-22 - Back to cashier accounts link works.
- [x] TC-CASH-23 - Existing password is not displayed.

## Input Validation

- [x] TC-CASH-24 - Empty name is rejected.
- [x] TC-CASH-25 - Invalid email is rejected.
- [x] TC-CASH-26 - Duplicate email is rejected.
- [x] TC-CASH-27 - Duplicate staff phone number is rejected.
- [x] TC-CASH-28 - Invalid phone number is rejected.
- [x] TC-CASH-29 - Password shorter than eight characters is rejected.

## Authentication and Authorization

- [x] TC-CASH-30 - New cashier can login using email.
- [x] TC-CASH-31 - New cashier can login using phone.
- [x] TC-CASH-32 - Incorrect password is rejected.
- [x] TC-CASH-33 - New cashier is redirected to Cashier Dashboard.
- [x] TC-CASH-34 - Cashier sidebar contains three authorized menus.
- [x] TC-CASH-35 - Cashier cannot access account management forms.
- [x] TC-CASH-36 - Cashier cannot access Owner password reset pages.

## Password Reset

- [x] TC-CASH-37 - Password reset page works.
- [x] TC-CASH-38 - Mismatched password confirmation is rejected.
- [x] TC-CASH-39 - Short replacement password is rejected.
- [x] TC-CASH-40 - Password reset succeeds.
- [x] TC-CASH-41 - Previous password is rejected.
- [x] TC-CASH-42 - New password works.
- [x] TC-CASH-43 - Previous staff session is invalidated on refresh.

## Account Status and Integration

- [x] TC-CASH-44 - Owner can deactivate cashier account.
- [x] TC-CASH-45 - Inactive cashier cannot login.
- [x] TC-CASH-46 - Inactive cashier session is rejected on refresh.
- [x] TC-CASH-47 - Cashier account can be reactivated.
- [x] TC-CASH-48 - Reactivated cashier can login.
- [x] TC-CASH-49 - Transaction history is preserved.
- [x] TC-CASH-50 - Existing Owner and Cashier authentication remains functional.
- [x] TC-CASH-51 - Customer Portal remains functional.
- [x] TC-CASH-52 - Application build succeeds.

## Business Rules

- Only Owner accounts may manage cashier accounts.
- The cashier role cannot be changed through cashier management.
- Email addresses must be unique across accounts.
- Staff phone identifiers must be unique among staff accounts.
- Passwords must contain at least eight characters.
- Cashier accounts are deactivated rather than physically deleted.
- Transaction history is preserved after deactivation.
- Password reset does not reactivate inactive accounts.
- Seven-day transaction counts include orders recorded by the cashier.

## Implementation Notes

- Passwords are hashed using ASP.NET Core PasswordHasher.
- Existing users table and security_stamp column are reused.
- Staff sessions are validated against account status and security stamp.
- Deactivation, password reset and account changes invalidate old staff sessions.
- Session invalidation is enforced on the next authenticated request.
- Customer tracking authentication remains a separate scheme.
- The reset password form follows the A6 visual style.
- No database schema migration was required.

## Conclusion

All 52 manual checks were reported as passed.

The results apply to Local Development QA.
Production security, concurrency and deployment readiness require
separate validation.

Status: PASSED - Local QA