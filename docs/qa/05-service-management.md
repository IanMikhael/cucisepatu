# QA Report - Service Management

## Test Information

- Module: Service Management
- Branch: qa/integration-testing
- Baseline commit: d7aea1b
- Testing date: 2026-12-26
- Environment: Local Development
- Roles: Admin (Owner) and Cashier
- Method: Manual functional, integration and regression testing
- Design reference: Figma A2 and A3

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| A2 - Service Management | 15 | 15 | 0 |
| A3 - Service Form | 24 | 24 | 0 |
| A2 - UI Regression | 8 | 8 | 0 |
| A3 - UI and Functional Regression | 16 | 16 | 0 |
| **Total** | **63** | **63** | **0** |

Success rate after UI adjustments: 100%.

## A2 - Service Management

- [x] TC-SVC-01 - Final UI matches Figma A2.
- [x] TC-SVC-02 - Add service button is available.
- [x] TC-SVC-03 - Service preservation notice is displayed.
- [x] TC-SVC-04 - All six table columns are displayed.
- [x] TC-SVC-05 - Service image and name appear together.
- [x] TC-SVC-06 - Active and inactive switches match Figma.
- [x] TC-SVC-07 - Service counters are dynamic.
- [x] TC-SVC-08 - Service data matches database.
- [x] TC-SVC-09 - Edit service button works.
- [x] TC-SVC-10 - Add service button works.
- [x] TC-SVC-11 - Service can be deactivated.
- [x] TC-SVC-12 - Service can be reactivated.
- [x] TC-SVC-13 - Inactive services are excluded from POS.
- [x] TC-SVC-14 - Historical transactions are preserved.
- [x] TC-SVC-15 - Cashier cannot access service management.

## A3 - Service Form

- [x] TC-SVC-16 - Final UI matches Figma A3.
- [x] TC-SVC-17 - Add and edit form titles are correct.
- [x] TC-SVC-18 - Service image and replacement button appear.
- [x] TC-SVC-19 - Price and duration fields are displayed.
- [x] TC-SVC-20 - Active service switch works.
- [x] TC-SVC-21 - New service can be created.
- [x] TC-SVC-22 - Service name and description can be updated.
- [x] TC-SVC-23 - Service price can be updated.
- [x] TC-SVC-24 - Estimated duration can be updated.
- [x] TC-SVC-25 - Image upload and replacement work.
- [x] TC-SVC-26 - Existing image is preserved without replacement.
- [x] TC-SVC-27 - Cancel action does not save changes.
- [x] TC-SVC-28 - Back to service management link works.
- [x] TC-SVC-29 - Empty service name is rejected.
- [x] TC-SVC-30 - Negative service price is rejected.
- [x] TC-SVC-31 - Invalid estimated duration is rejected.
- [x] TC-SVC-32 - Unsupported file format is rejected.
- [x] TC-SVC-33 - Images larger than 2 MB are rejected.
- [x] TC-SVC-34 - New active service appears in POS.
- [x] TC-SVC-35 - Updated service price appears in POS.
- [x] TC-SVC-36 - Historical transaction amounts remain unchanged.
- [x] TC-SVC-37 - Updated images appear in Owner and Cashier POS.
- [x] TC-SVC-38 - Cashier cannot access service forms directly.
- [x] TC-SVC-39 - Application build succeeds.

## A2 - UI Regression

- [x] TC-SVC-40 - Active switch displays blue state.
- [x] TC-SVC-41 - Inactive switch displays gray state.
- [x] TC-SVC-42 - Switch updates service status.
- [x] TC-SVC-43 - Active and inactive service counts update.
- [x] TC-SVC-44 - Existing service images remain visible.
- [x] TC-SVC-45 - Add and edit actions remain functional.
- [x] TC-SVC-46 - POS integration remains functional.
- [x] TC-SVC-47 - Application build succeeds.

## A3 - UI and Functional Regression

- [x] TC-SVC-48 - Form layout matches Figma A3.
- [x] TC-SVC-49 - Add and edit form titles are dynamic.
- [x] TC-SVC-50 - Existing image is displayed.
- [x] TC-SVC-51 - New image preview works.
- [x] TC-SVC-52 - Price and duration fields are aligned.
- [x] TC-SVC-53 - Active switch matches Figma.
- [x] TC-SVC-54 - Service management sidebar remains active.
- [x] TC-SVC-55 - Service creation remains functional.
- [x] TC-SVC-56 - Service editing remains functional.
- [x] TC-SVC-57 - Image replacement remains functional.
- [x] TC-SVC-58 - Existing images remain preserved.
- [x] TC-SVC-59 - Cancel and back navigation work.
- [x] TC-SVC-60 - Updated prices and images appear in POS.
- [x] TC-SVC-61 - Historical transaction amounts remain unchanged.
- [x] TC-SVC-62 - A2 remains functional.
- [x] TC-SVC-63 - Application build succeeds.

## Business Rules

- Service management is restricted to the Owner role.
- Services cannot be physically deleted through service management.
- Inactive services are hidden from POS.
- Historical transaction amounts remain unchanged.
- Price updates apply to new transactions.
- Supported image formats: JPG, PNG and WebP.
- Maximum service image size: 2 MB.
- Existing images are preserved unless replaced.

## Implementation Notes

The A2 list and A3 form were adjusted to match the approved
Figma prototypes.

Changes include status switches, table styling, image preview,
form layout and active sidebar navigation.

Existing service controller logic, database schema and POS
integration were preserved.

## Conclusion

All 63 manual checks were reported as passed.

The results apply to Local Development QA.
Production readiness and broader security validation require
separate testing.

Status: PASSED - Local QA