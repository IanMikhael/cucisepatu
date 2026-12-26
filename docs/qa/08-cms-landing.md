# QA Report - Content Management and Landing Page

## Test Information

- Module: Content Management System and Landing Page
- Branch: qa/integration-testing
- Baseline commit: f0c3056
- Implementation commit: 0e8b4c4
- Testing period: 2026-12-26 to 2026-12-27
- Environment: Local Development
- Design reference: Figma A7 and L1
- Method: Manual functional, integration and regression testing

## Summary

| Component | Total | Passed | Failed |
|---|---:|---:|---:|
| A7 Stage 1 - Interface and Navigation | 6 | 6 | 0 |
| A7 Stage 1 - Hero Banner Editor | 10 | 10 | 0 |
| A7 Stage 1 - Section Management | 4 | 4 | 0 |
| A7 Stage 1 - Preview and Publishing | 8 | 8 | 0 |
| A7 Stage 1 - Security and Regression | 6 | 6 | 0 |
| A7 Stage 2 - Service Workflow | 4 | 4 | 0 |
| A7 Stage 2 - Before and After Gallery | 10 | 10 | 0 |
| A7 Stage 2 - Customer Testimonials | 5 | 5 | 0 |
| A7 Stage 2 - Location and Business Hours | 4 | 4 | 0 |
| A7 Stage 2 - Seasonal Promotion | 5 | 5 | 0 |
| A7 Stage 2 - Integration and Regression | 6 | 6 | 0 |
| L1 - Interface and Navigation | 6 | 6 | 0 |
| L1 - Service Management Integration | 10 | 10 | 0 |
| L1 - CMS Integration | 8 | 8 | 0 |
| L1 - Regression | 6 | 6 | 0 |
| **Total** | **98** | **98** | **0** |

Success rate: 100%

## A7 Stage 1 - Interface and Navigation

- [x] TC-CMS-01 - UI matches Figma A7.
- [x] TC-CMS-02 - Eight Owner menu items are displayed.
- [x] TC-CMS-03 - CMS navigation is active.
- [x] TC-CMS-04 - Owner identity is displayed dynamically.
- [x] TC-CMS-05 - Sidebar links work.
- [x] TC-CMS-06 - Seven content sections are displayed.

## Hero Banner Editor

- [x] TC-CMS-07 - Main heading can be edited.
- [x] TC-CMS-08 - Subtitle can be edited.
- [x] TC-CMS-09 - Primary button text can be edited.
- [x] TC-CMS-10 - Primary button links to order tracking.
- [x] TC-CMS-11 - Three statistics can be edited.
- [x] TC-CMS-12 - JPG and PNG uploads work.
- [x] TC-CMS-13 - New image preview works.
- [x] TC-CMS-14 - Images exceeding 2 MB are rejected.
- [x] TC-CMS-15 - Invalid image formats are rejected.
- [x] TC-CMS-16 - Empty heading is rejected.

## Section Management

- [x] TC-CMS-17 - Visibility toggles work.
- [x] TC-CMS-18 - Drag and drop ordering works.
- [x] TC-CMS-19 - Move up and move down actions work.
- [x] TC-CMS-20 - Selecting a section opens its editor.

## Preview and Publishing

- [x] TC-CMS-21 - Preview opens in a new tab.
- [x] TC-CMS-22 - Preview displays unpublished changes.
- [x] TC-CMS-23 - Public page remains unchanged before publishing.
- [x] TC-CMS-24 - Save and publish succeeds.
- [x] TC-CMS-25 - Published changes appear on the public page.
- [x] TC-CMS-26 - Changes persist after refresh.
- [x] TC-CMS-27 - Publisher identity and timestamp are dynamic.
- [x] TC-CMS-28 - Section order and visibility persist.

## Security and Regression

- [x] TC-CMS-29 - Cashier cannot access CMS.
- [x] TC-CMS-30 - Cashier cannot publish content.
- [x] TC-CMS-31 - Visitors can access the landing page.
- [x] TC-CMS-32 - Order tracking button works.
- [x] TC-CMS-33 - Other Owner modules remain functional.
- [x] TC-CMS-34 - Application build succeeds.

## A7 Stage 2 - Service Workflow

- [x] TC-CMS-35 - Four workflow steps are displayed.
- [x] TC-CMS-36 - Step titles can be edited.
- [x] TC-CMS-37 - Step descriptions can be edited.
- [x] TC-CMS-38 - Workflow changes appear in preview and after publishing.

## Before and After Gallery

- [x] TC-CMS-39 - Existing photo pairs remain available.
- [x] TC-CMS-40 - Gallery captions can be edited.
- [x] TC-CMS-41 - Before photo can be replaced.
- [x] TC-CMS-42 - After photo can be replaced.
- [x] TC-CMS-43 - New photo pairs can be added.
- [x] TC-CMS-44 - Maximum three photo pairs is enforced.
- [x] TC-CMS-45 - Photo pairs can be removed.
- [x] TC-CMS-46 - Image format and size are validated.
- [x] TC-CMS-47 - Incomplete photo pairs are rejected.
- [x] TC-CMS-48 - Published gallery changes appear publicly.

## Customer Testimonials

- [x] TC-CMS-49 - Three testimonials can be edited.
- [x] TC-CMS-50 - Customer names can be edited.
- [x] TC-CMS-51 - Review text can be edited.
- [x] TC-CMS-52 - Ratings between 1 and 5 can be selected.
- [x] TC-CMS-53 - Ratings and customer initials are accurate.

## Location and Business Hours

- [x] TC-CMS-54 - Store address can be edited.
- [x] TC-CMS-55 - Business hours can be edited.
- [x] TC-CMS-56 - Phone number can be edited.
- [x] TC-CMS-57 - Google Maps link follows the latest address.

## Seasonal Promotion

- [x] TC-CMS-58 - Promotion title and description can be edited.
- [x] TC-CMS-59 - Promotion image can be uploaded and removed.
- [x] TC-CMS-60 - Active promotion appears after publishing.
- [x] TC-CMS-61 - Inactive promotion is hidden.
- [x] TC-CMS-62 - Active promotion without a description is rejected.

## Stage 2 Integration and Regression

- [x] TC-CMS-63 - Previous Hero Banner content is preserved.
- [x] TC-CMS-64 - Preview displays all section changes.
- [x] TC-CMS-65 - Public page uses the last published content.
- [x] TC-CMS-66 - All section changes persist after refresh.
- [x] TC-CMS-67 - Visibility toggles and ordering remain functional.
- [x] TC-CMS-68 - Application build succeeds.

## L1 - Interface and Navigation

- [x] TC-CMS-69 - Landing page matches Figma L1.
- [x] TC-CMS-70 - Hero Banner matches CMS content.
- [x] TC-CMS-71 - Navigation links lead to the correct sections.
- [x] TC-CMS-72 - Navigation follows section order and visibility.
- [x] TC-CMS-73 - Mobile layout is responsive.
- [x] TC-CMS-74 - Order tracking button works.

## Service Management Integration

- [x] TC-CMS-75 - Service images match Owner uploads.
- [x] TC-CMS-76 - Service names and descriptions match database.
- [x] TC-CMS-77 - Service prices match database.
- [x] TC-CMS-78 - Service estimates match database.
- [x] TC-CMS-79 - Updated images appear after refresh.
- [x] TC-CMS-80 - Updated prices appear after refresh.
- [x] TC-CMS-81 - Updated estimates appear after refresh.
- [x] TC-CMS-82 - Inactive services are excluded.
- [x] TC-CMS-83 - Reactivated services are displayed.
- [x] TC-CMS-84 - Missing images display a placeholder.

## CMS Integration

- [x] TC-CMS-85 - Workflow changes appear publicly.
- [x] TC-CMS-86 - Gallery changes appear publicly.
- [x] TC-CMS-87 - Testimonial and rating changes appear publicly.
- [x] TC-CMS-88 - Location and business hours match CMS.
- [x] TC-CMS-89 - Google Maps link matches the store address.
- [x] TC-CMS-90 - Promotion visibility follows CMS settings.
- [x] TC-CMS-91 - Section order follows Owner settings.
- [x] TC-CMS-92 - Unpublished changes remain private.

## L1 Regression

- [x] TC-CMS-93 - Owner POS remains functional.
- [x] TC-CMS-94 - Cashier POS remains functional.
- [x] TC-CMS-95 - POS displays accurate service duration.
- [x] TC-CMS-96 - Customer Portal remains functional.
- [x] TC-CMS-97 - Existing CMS content is preserved.
- [x] TC-CMS-98 - Application build succeeds.

## Conclusion

All 98 manual checks were reported or confirmed as passed.

Results apply to the Local Development environment.
Production deployment, durable CMS storage, production content
verification and concurrent publication require separate validation.

Status: PASSED - Local QA