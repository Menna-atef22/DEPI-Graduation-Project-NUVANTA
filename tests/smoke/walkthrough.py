"""
Smoke test against a RUNNING API and a database seeded with GROUP1-12 (Development environment, Auth:DevSeedPassword set
in user-secrets). Walks the spec's demonstration with the seeded users and checks every control point:
    dotnet run --project backend/Nuvanta.API --launch-profile https
    python -I tests/smoke/walkthrough.py
Against another stack (e.g. docker compose on :8080): set NUVANTA_BASE=http://localhost:8080/api/v1 and NUVANTA_PASSWORD.
It creates a new budget, request, order, invoice and payment on every run (names are unique), so use a dev database.
"""
import json, ssl, subprocess, sys, urllib.request, urllib.error
import os
BASE=os.environ.get("NUVANTA_BASE","https://localhost:7197/api/v1")
ctx=ssl._create_unverified_context()
pw=os.environ.get("NUVANTA_PASSWORD") or [l.split(" = ",1)[1] for l in subprocess.check_output(["dotnet","user-secrets","list","--project",__import__("os").path.join(__import__("os").path.dirname(__import__("os").path.abspath(__file__)),"..","..","backend","Nuvanta.API")],text=True).splitlines() if l.startswith("Auth:DevSeedPassword")][0]
tokens={}
def call(method, path, body=None, who=None, expect=(200,201)):
    h={"Content-Type":"application/json"}
    if who: h["Authorization"]="Bearer "+tokens[who]
    req=urllib.request.Request(BASE+path, data=None if body is None else json.dumps(body).encode(), method=method, headers=h)
    try:
        r=urllib.request.urlopen(req,context=ctx); code=r.status; txt=r.read().decode()
    except urllib.error.HTTPError as e:
        code=e.code; txt=e.read().decode()
    j=json.loads(txt) if txt.strip() else None
    ok = code in expect
    print(("OK  " if ok else "FAIL"), method, path, code, "" if ok else txt[:300])
    if not ok: sys.exit(1)
    return j
def login(key,email):
    r=call("POST","/auth/login",{"email":email,"password":pw}); tokens[key]=r["accessToken"]; return r
for k,e in {"fin":"finance.manager@advancedtech.com","cfo":"cfo@advancedtech.com","emp":"employee@advancedtech.com","itm":"it.manager@advancedtech.com","proc":"sara.ali@advancedtech.com","wh":"wh.officer@advancedtech.com","acc":"accountant@advancedtech.com","aud":"auditor@advancedtech.com"}.items():
    r=login(k,e)
print("accountant perms:", sorted(r["user"]["permissions"]) if k=="acc" else "")
b=call("POST","/budgets",{"financialPeriodID":1,"budgetName":"Walk "+__import__("time").strftime("%H%M%S"),"totalAmount":200000,"currencyCode":"EGP"},"fin")
bid=b["budgetID"]
call("POST",f"/budgets/{bid}/allocations",{"allocations":[{"allocationId":None,"departmentId":5,"costCenterId":None,"categoryId":None,"allocatedAmount":100000}]},"fin")
call("POST",f"/budgets/{bid}/submit",None,"fin")
call("POST",f"/budgets/{bid}/approve",{},"fin",expect=(403,)) 
call("POST",f"/budgets/{bid}/approve",{},"cfo")
pr=call("POST","/purchase-requests",{"departmentID":5,"budgetID":bid,"costCenterID":None,"justification":"Walkthrough laptops","items":[{"itemID":1,"itemDescription":"Laptop","quantity":2,"estimatedUnitPrice":4500}]},"emp")
prid=pr["request"]["purchaseRequestID"]
call("POST",f"/purchase-requests/{prid}/submit",None,"emp")
call("POST",f"/purchase-requests/{prid}/approve",{"comments":"self"},"emp",expect=(403,))
call("POST",f"/purchase-requests/{prid}/approve",{"comments":"ok"},"itm")
s=call("GET",f"/budgets/{bid}/summary",None,"fin"); print("   committed",s["committedAmount"],"spent",s["spentAmount"])
po=call("POST","/purchase-orders",{"purchaseRequestID":prid,"supplierID":1},"proc")
poid=po["order"]["purchaseOrderID"]; line=po["lines"][0]["purchaseOrderItemID"]
call("POST",f"/purchase-orders/{poid}/submit",None,"proc")
call("POST","/goods-receipts",{"purchaseOrderID":poid,"warehouseID":1,"lines":[{"purchaseOrderItemID":line,"receivedQuantity":2,"acceptedQuantity":2,"rejectedQuantity":0}]},"wh")
inv=call("POST","/supplier-invoices",{"purchaseOrderID":poid,"invoiceNumber":"WALK-"+str(poid),"invoiceDate":"2026-03-01","lines":[{"purchaseOrderItemID":line,"description":"Laptops","quantity":2,"unitPrice":4500,"taxAmount":0,"discountAmount":0}]},"acc")
iid=inv["invoice"]["supplierInvoiceID"]
v=call("POST",f"/supplier-invoices/{iid}/validate",None,"acc"); print("   invoice status",v["invoice"]["status"])
pay=call("POST","/payments",{"supplierID":1,"paymentMethod":"Sandbox","paymentReference":"WALK-PAY-"+str(poid),"allocations":[{"supplierInvoiceID":iid,"amount":9000}]},"acc")
payid=pay["payment"]["paymentID"]
call("POST",f"/payments/{payid}/confirm",{"cashAccountID":1},"acc",expect=(403,))
c=call("POST",f"/payments/{payid}/confirm",{"cashAccountID":1},"fin"); print("   payment",c["payment"]["status"],"ledger",c["ledgerEntryID"])
call("POST",f"/payments/{payid}/confirm",{"cashAccountID":1},"fin")
s=call("GET",f"/budgets/{bid}/summary",None,"fin"); print("   committed",s["committedAmount"],"spent",s["spentAmount"],"available",s["availableAmount"])
e=call("GET","/ledger/journal-entries?pageSize=50",None,"acc"); print("   ledger entries",e["totalCount"], all(x["totalDebit"]==x["totalCredit"] for x in e["items"]))
n=call("GET","/notifications",None,"emp"); print("   employee notifications",[x["notificationType"] for x in n["items"]])
a=call("GET","/audit-logs?pageSize=100",None,"aud"); print("   audit rows",a["totalCount"], sorted({x["actionType"] for x in a["items"]})[:6])
d=call("GET","/dashboard/overview",None,"fin"); print("   dashboard",{k:d[k] for k in ("unpaidInvoicesCount","paymentsCompletedAmount","myPendingApprovals")})
print("WALKTHROUGH PASSED")
