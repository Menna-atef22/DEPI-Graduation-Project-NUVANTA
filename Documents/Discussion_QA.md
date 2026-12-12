# NUVANTA: Questions you may be asked

Short, honest answers. If you do not know something, say so and show where it is in the repo. Never claim something that is not built.

## The project

**What is NUVANTA in one sentence?**
One system that follows a company's money from budget to payment, with approvals, control and an audit trail at every step.

**Why did you choose it?**
Purchasing and finance in many companies run on e-mail and spreadsheets. That causes overspending, slow approvals, double payments and no record of who did what.

**What is not built?**
The Should / Could items: PDF or native Excel export (CSV works), budget transfers, period close, stock issue and transfer, approval delegation, session list, and low-stock or threshold notifications. All 36 Must requirements are built. The list is in `Documents/Defect_Register.md` (O-09).

**What did you not test?**
Load (so we give no performance numbers), HTTPS on a real server, and two real companies running together.

## "AI-Powered"

**Where is the AI?**
There is no machine learning model and no external AI service. The insights are fixed, explainable rules: anomaly alerts (for example a payment more than 3 times the supplier's average), budget risk (spent versus time passed) and a cash forecast (recent average movement). The help assistant answers only from built-in help topics. Every result says which rule produced it.

**Why no real AI?**
No AI provider was approved for the project, and a rule that explains itself is safer for money. The assistant interface is ready to be connected to a provider later.

## Design and technology

**Why layered, with four projects?**
Domain, Application, Infrastructure and API. Dependencies point inward only, so business rules live in services and are easy to test without the web or the database.

**Why database-first?**
The ERD and the SQL scripts came from the analysis phase (20 scripts, run in order). EF Core maps the existing tables with Fluent API. We keep the table names as designed.

**The guides mention React. Why Angular?**
The project track is Full Stack .NET and the team built the frontend in Angular 22. We applied the ideas of the guides, not their React code.

**Why Docker?**
So anyone can start the whole system (SQL Server, API, web, mail inbox) with one command.

**Why decimal for money?**
Floating point numbers cannot represent cents exactly. Money is always `decimal`.

## Security

**How do you protect the system?**
Sign-in with JWT, a refresh token that is used once, account lockout after repeated failures, rate limiting, hashed tokens, a permission check on every endpoint on the server, company and data scope, and an audit log that cannot be edited.

**Is hiding a button enough?**
No. The server checks the permission on every call. A test walks through every endpoint and checks that it refuses a request with no token or with the wrong permission.

**What is maker-checker?**
Whoever creates a financial request can never approve it. The API answers `403 MAKER_CANNOT_APPROVE`.

**Can a company see another company's data?**
No. The company comes from the token, never from the request. Asking for another company's record returns 404. This is enforced in the services; the isolation has been tested but not run with two real companies.

**Can a user give themselves more power?**
No. A user cannot grant a role or permission above their own, and cannot change someone ranked above them.

## Finance rules

**How do you stop a double payment?**
Confirming a payment is idempotent: it settles and posts once only, and a repeated reference returns the same payment. A failed payment leaves the invoice unpaid.

**What if two people approve at the same time?**
The budget row has a version number (optimistic locking). One approval wins and the other gets `409`. `tests/smoke/concurrency.py` proves it against a real database.

**How does three-way matching work?**
The invoice is compared with the purchase order and the goods receipt: supplier, quantity and price. A difference gives a clear code such as `PRICE_MISMATCH` or `QTY_EXCEEDS_RECEIPT`, and the invoice is not payable.

**Why a reversal entry instead of editing?**
Accounting records must be traceable. A posted entry is never changed; a mistake is fixed by a new entry that cancels it.

## Quality

**How do you know it works?**
217 unit tests, 62 integration tests, 89 frontend tests and 22 browser tests. On every push, GitHub Actions builds with warnings as errors, runs the tests, starts the whole Docker stack on a clean database, runs the full scenario and the race-condition checks, and looks for committed secrets.

**Did the tests find real bugs?**
Yes. An integration test found that confirming a payment did not save the invoice status. It was fixed and the test stays.

## The team

**What did each person do?**
Fill this in together before the discussion, and make sure each person can open the code of their part.

| Member | Part | Where in the repo |
|---|---|---|
| Menna Atef (team lead) | | |
| Nour Hany | | |
| Weam Emad | | |
| Nourhan Fawzy | | |
| Omar Mohamed | | |

## Where to find things

| Need | File |
|---|---|
| Live status and remaining work | `Documents/STATUS.md` |
| Each requirement and where it is tested | `Documents/Requirements_Traceability.md` |
| All endpoints | `Documents/API_Documentation.md` |
| Test strategy and results | `Documents/Test_Plan_and_Report.md` |
| Security checklist | `Documents/Security_Checklist.md` |
| Deployment, backup, rollback | `Documents/Deployment_Guide.md` |
