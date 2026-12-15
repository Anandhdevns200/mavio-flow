using Mavio.Flow.Domain;

var now = DateTimeOffset.UtcNow;
var state = WorkspaceState.Seed(now);
var request = state.Requests[0];
Reject(() => state.Apply("decision", new() { ["request"] = request.Id, ["actor"] = "Finance", ["decision"] = "Approve" }, now));
state.Apply("delegate", new() { ["from"] = "Manager", ["to"] = "People", ["until"] = now.AddDays(1).ToString("yyyy-MM-dd") }, now);
state.Apply("decision", new() { ["request"] = request.Id, ["actor"] = "People", ["decision"] = "Approve" }, now);
Check(state.Requests[0].State == "Pending" && state.Requests[0].Step == 1, "Approval must advance exactly one step.");
state.Apply("decision", new() { ["request"] = request.Id, ["actor"] = "Finance", ["decision"] = "Return", ["note"] = "Update supplier" }, now);
Check(state.Requests[0].State == "Returned", "Returned request remains editable through resubmission.");
state.Apply("resubmit", new() { ["request"] = request.Id, ["note"] = "Supplier confirmed" }, now);
Check(state.Requests[0].Step == 0 && state.Decisions.Count == 3, "Resubmission restarts approvals and retains history.");
state.Apply("escalate", new(), now.AddDays(3));
Check(state.Requests.All(x => x.Escalated), "Overdue requests are escalated.");
Console.WriteLine("Flow domain tests passed.");

static void Check(bool result, string message) { if (!result) throw new Exception(message); }
static void Reject(Action action)
{
    try { action(); }
    catch (ProductConflict) { return; }
    throw new Exception("Unassigned role was able to approve.");
}
