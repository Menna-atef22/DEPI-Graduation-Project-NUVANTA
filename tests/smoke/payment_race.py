"""
Race-condition check for payment CREATION against a RUNNING API (see walkthrough.py for setup).
Each round builds one validated 9,000 invoice, then two payments of 9,000 (different references) are created at the same
instant. Exactly one may be accepted; the other must be refused (409 CONCURRENCY_CONFLICT or 400 OVERPAYMENT).
    python -I tests/smoke/payment_race.py [rounds]
"""
import json, os, ssl, subprocess, sys, threading, time, urllib.error, urllib.request

BASE = os.environ.get("NUVANTA_BASE", "https://localhost:7197/api/v1")
ctx = ssl._create_unverified_context()
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "backend", "Nuvanta.API")
pw = os.environ.get("NUVANTA_PASSWORD") or [l.split(" = ", 1)[1] for l in subprocess.check_output(["dotnet", "user-secrets", "list", "--project", root], text=True).splitlines() if l.startswith("Auth:DevSeedPassword")][0]
tok = {}

def call(method, path, body=None, who=None):
    h = {"Content-Type": "application/json"}
    if who: h["Authorization"] = "Bearer " + tok[who]
    req = urllib.request.Request(BASE + path, data=None if body is None else json.dumps(body).encode(), method=method, headers=h)
    try:
        r = urllib.request.urlopen(req, context=ctx); code, txt = r.status, r.read().decode()
    except urllib.error.HTTPError as e:
        code, txt = e.code, e.read().decode()
    return code, (json.loads(txt) if txt.strip() else None)

for k, e in {"fin": "finance.manager@advancedtech.com", "cfo": "cfo@advancedtech.com", "emp": "employee@advancedtech.com",
             "itm": "it.manager@advancedtech.com", "proc": "sara.ali@advancedtech.com", "wh": "wh.officer@advancedtech.com",
             "acc": "accountant@advancedtech.com"}.items():
    tok[k] = call("POST", "/auth/login", {"email": e, "password": pw})[1]["accessToken"]

def must(res, *ok):
    assert res[0] in (ok or (200, 201)), res
    return res[1]

rounds = int(sys.argv[1]) if len(sys.argv) > 1 else 8
stamp = time.strftime("%H%M%S")
double = 0
for n in range(rounds):
    bid = must(call("POST", "/budgets", {"financialPeriodID": 1, "budgetName": f"PayRace {stamp}-{n}", "totalAmount": 100000, "currencyCode": "EGP"}, "fin"))["budgetID"]
    must(call("POST", f"/budgets/{bid}/allocations", {"allocations": [{"allocationId": None, "departmentId": 5, "costCenterId": None, "categoryId": None, "allocatedAmount": 60000}]}, "fin"))
    must(call("POST", f"/budgets/{bid}/submit", None, "fin")); must(call("POST", f"/budgets/{bid}/approve", {}, "cfo"))
    pr = must(call("POST", "/purchase-requests", {"departmentID": 5, "budgetID": bid, "costCenterID": None, "justification": "pay race", "items": [{"itemID": 1, "itemDescription": "Laptop", "quantity": 2, "estimatedUnitPrice": 4500}]}, "emp"))["request"]["purchaseRequestID"]
    must(call("POST", f"/purchase-requests/{pr}/submit", None, "emp")); must(call("POST", f"/purchase-requests/{pr}/approve", {"comments": "ok"}, "itm"))
    po = must(call("POST", "/purchase-orders", {"purchaseRequestID": pr, "supplierID": 1}, "proc"))
    poid, line = po["order"]["purchaseOrderID"], po["lines"][0]["purchaseOrderItemID"]
    must(call("POST", f"/purchase-orders/{poid}/submit", None, "proc"))
    must(call("POST", "/goods-receipts", {"purchaseOrderID": poid, "warehouseID": 1, "lines": [{"purchaseOrderItemID": line, "receivedQuantity": 2, "acceptedQuantity": 2, "rejectedQuantity": 0}]}, "wh"))
    iid = must(call("POST", "/supplier-invoices", {"purchaseOrderID": poid, "invoiceNumber": f"PR-{stamp}-{n}", "invoiceDate": "2026-03-01", "lines": [{"purchaseOrderItemID": line, "description": "Laptops", "quantity": 2, "unitPrice": 4500, "taxAmount": 0, "discountAmount": 0}]}, "acc"))["invoice"]["supplierInvoiceID"]
    must(call("POST", f"/supplier-invoices/{iid}/validate", None, "acc"))

    results, gate = [], threading.Barrier(2)
    def pay(k):
        gate.wait()
        code, body = call("POST", "/payments", {"supplierID": 1, "paymentMethod": "Sandbox", "paymentReference": f"PRACE-{stamp}-{n}-{k}", "allocations": [{"supplierInvoiceID": iid, "amount": 9000}]}, "acc")
        results.append((code, (body or {}).get("code")))
    ts = [threading.Thread(target=pay, args=(k,)) for k in range(2)]
    [t.start() for t in ts]; [t.join() for t in ts]
    accepted = sum(1 for c, _ in results if c in (200, 201))
    bad = accepted != 1
    double += bad
    print(f"round {n+1}: {sorted(results, key=str)} accepted {accepted} {'<-- BOTH ACCEPTED' if accepted > 1 else 'ok'}")
print(f"\n{double} of {rounds} rounds accepted two payments for one invoice")
sys.exit(1 if double else 0)
