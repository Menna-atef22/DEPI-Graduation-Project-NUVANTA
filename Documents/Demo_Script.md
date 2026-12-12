# NUVANTA: Demo script (10 minutes)

One story, six people, one system: **buying laptops for the IT department**, from budget to payment.
The "Say" column is a suggestion in simple Arabic. Use your own words.

## Before the demo (do this the day before, on the presenting laptop)

| Check | How |
|---|---|
| Docker is running | Docker Desktop is open (or WSL Docker is started) |
| The stack starts | `docker compose up -d --build` in the repo folder, then wait about 2 minutes |
| The app opens | http://localhost:8080 shows the login page |
| Demo logins work | `.env` has `ASPNETCORE_ENVIRONMENT=Development` and a value for `AUTH_DEV_SEED_PASSWORD`. All demo users share that password. Do not write it on a slide |
| The mail inbox opens | http://localhost:8025 (Mailpit), only needed if you show "forgot password" |
| A fresh start is clean | `docker compose down -v` then `up` again gives an empty, seeded database |
| Backup is ready | A 2-minute screen recording of the whole story, and screenshots of each step |

Use one browser window per person (or private windows) so you can switch people without signing out each time.

## The people (all `@advancedtech.com`)

| Role | Email | Used for |
|---|---|---|
| Finance Manager | `finance.manager@` | Creates the budget |
| CFO | `cfo@` | Approves the budget, approves large requests |
| Employee (IT) | `employee@` | Raises the purchase request |
| IT Manager | `it.manager@` | First approver of the request |
| Procurement Manager | `proc.manager@` | Creates the purchase order |
| Warehouse Officer | `wh.officer@` | Records goods received |
| Accountant | `accountant@` | Records the supplier invoice and the payment |
| Auditor | `auditor@` | Shows the read-only audit trail |

## The story

| # | Sign in as | Do this | Say (suggestion) |
|---|---|---|---|
| 1 | Finance Manager | **Budgets** > new budget for the current period, 100,000 EGP, allocate it to the IT department, **Submit** | "القسم المالي بيعمل ميزانية ويوزعها على الأقسام." |
| 2 | Finance Manager | Try **Approve** on the same budget | "مش هيقدر. اللي عمل الميزانية مايقدرش يوافق عليها، ده الـ maker-checker." (Expect a refusal) |
| 3 | CFO | **Budgets** > open it > **Approve** | "المدير المالي هو اللي يوافق." |
| 4 | Employee | **Purchase requests** > New request: "Laptops", quantity 2, unit price 500. **Save draft**, attach a file, **Submit** | "الموظف بيطلب، ومفيش حاجة بتتصرف لسه." |
| 5 | IT Manager | **Approvals** > open the request > **Approve** | "المدير المباشر بيوافق. الطلب الصغير بيخلص هنا، والأكبر من 50,000 بيحتاج المدير المالي كمان، وفوق 250,000 المدير التنفيذي." |
| 6 | Employee | Open the request again | "اتحجزت الميزانية مرة واحدة، والحالة بقت Approved." |
| 7 | Procurement Manager | **Purchase orders** > create from the approved request, choose a supplier, **Submit** | "المشتريات بتحول الطلب لأمر شراء للمورد." |
| 8 | Warehouse Officer | **Goods receipts** > record the goods against the order | "المخزن بيستلم، والمخزون بيزيد في نفس اللحظة." Then open **Inventory** to show the stock |
| 9 | Accountant | **Invoices** > register the supplier invoice > **Validate** | "النظام بيطابق الفاتورة مع أمر الشراء والاستلام. لو السعر أو الكمية مختلفة بيرفضها." |
| 10 | Accountant | **Payments** > record a payment for the invoice | "المحاسب بيسجل الدفع بس، مايقدرش يأكده." |
| 11 | Finance Manager or CFO | **Payments** > open it > **Confirm** | "الأكد بيتعمل من شخص تاني. الفاتورة اتسددت، والخزنة اتحدثت، وفي قيد محاسبي اتسجل." |
| 12 | Finance Manager | **Ledger** > open the new journal entry | "القيد متوازن (مدين = دائن) ومايتعدلش، لو في غلطة بنعمل قيد عكسي." |
| 13 | Auditor | **Audit log** | "كل خطوة اتسجلت: مين، إمتى، وإيه اللي اتغير. والمراجع للقراءة بس." |

If you have two extra minutes, show one of these:

- **Dashboards:** sign in as CEO, then as Warehouse Manager. Each role sees a different home page.
- **Insights:** CFO > Insights: anomaly alerts, budget risk, cash forecast (say clearly that these are rules, not machine learning).
- **Reports:** a report with CSV export.
- **Help assistant:** the chat panel answers "how do I approve a request?".

## If something goes wrong

| Problem | What to do |
|---|---|
| Login says "invalid credentials" | Check the password in `.env`, and that `ASPNETCORE_ENVIRONMENT=Development` |
| A page shows 403 | You are signed in as the wrong person. That is the system working, so explain it and switch person |
| The stack is not up | Play the recording while you restart it |
| Too many sign-ins | The sign-in limit is 10 per minute per address. Wait one minute |
