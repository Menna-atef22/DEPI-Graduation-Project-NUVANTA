"""
Race-condition check against a RUNNING API (see walkthrough.py for setup).
Each round: a 60,000 allocation, two purchase requests of 40,000 each (one approval level), and the direct manager approving BOTH at the same
instant. Only one may commit money; the other must be refused. Prints the committed amount of every round.
    python -I tests/smoke/concurrency.py [rounds]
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

for k, e in {"fin": "finance.manager@advancedtech.com", "cfo": "cfo@advancedtech.com", "emp": "employee@advancedtech.com", "itm": "it.manager@advancedtech.com"}.items():
    tok[k] = call("POST", "/auth/login", {"email": e, "password": pw})[1]["accessToken"]

rounds = int(sys.argv[1]) if len(sys.argv) > 1 else 10
overspent = 0
for n in range(rounds):
    _, b = call("POST", "/budgets", {"financialPeriodID": 1, "budgetName": f"Race {time.strftime('%H%M%S')}-{n}", "totalAmount": 100000, "currencyCode": "SAR"}, "fin")
    bid = b["budgetID"]
    call("POST", f"/budgets/{bid}/allocations", {"allocations": [{"allocationId": None, "departmentId": 5, "costCenterId": None, "categoryId": None, "allocatedAmount": 60000}]}, "fin")
    call("POST", f"/budgets/{bid}/submit", None, "fin"); call("POST", f"/budgets/{bid}/approve", {}, "cfo")
    ids = []
    for i in range(2):
        _, pr = call("POST", "/purchase-requests", {"departmentID": 5, "budgetID": bid, "costCenterID": None, "justification": f"race {i}", "items": [{"itemID": 1, "itemDescription": "Server", "quantity": 1, "estimatedUnitPrice": 40000}]}, "emp")
        pid = pr["request"]["purchaseRequestID"]; code, _ = call("POST", f"/purchase-requests/{pid}/submit", None, "emp"); assert code == 200, code
        ids.append(pid)
    results, gate = [], threading.Barrier(2)
    def approve(pid):
        gate.wait(); results.append(call("POST", f"/purchase-requests/{pid}/approve", {"comments": "go"}, "itm")[0])
    ts = [threading.Thread(target=approve, args=(p,)) for p in ids]
    [t.start() for t in ts]; [t.join() for t in ts]
    committed = call("GET", f"/budgets/{bid}/summary", None, "fin")[1]["committedAmount"]
    bad = committed > 60000
    overspent += bad
    print(f"round {n+1}: statuses {sorted(results)} committed {committed:,.0f} {'<-- OVERSPENT' if bad else 'ok'}")
print(f"\n{overspent} of {rounds} rounds overspent the allocation")
sys.exit(1 if overspent else 0)
