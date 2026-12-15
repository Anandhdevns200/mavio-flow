using System.Globalization;

namespace Mavio.Flow.Domain;

public sealed record Definition(string Id, string Name, string[] Stages, CustomField[] Fields, int EscalationHours);
public sealed record Request(string Id, string Workflow, string Title, string Requester, string State, int Step,
    string[] Stages, DateTimeOffset Due, int EscalationHours, bool Escalated, Dictionary<string, string> Answers);
public sealed record Delegation(string From, string To, DateTimeOffset Until);
public sealed record Decision(DateTimeOffset At, string RequestId, string Actor, string Action, string Note);

public sealed class WorkspaceState
{
    private static readonly string[] Roles = ["Manager", "Finance", "People", "IT", "Director"];
    public List<Definition> Definitions { get; init; } = [];
    public List<Request> Requests { get; init; } = [];
    public List<Delegation> Delegations { get; init; } = [];
    public List<Decision> Decisions { get; init; } = [];
    public List<Activity> Audit { get; init; } = [];
    public List<Activity> Notices { get; init; } = [];

    public static WorkspaceState Seed(DateTimeOffset now)
    {
        var state = new WorkspaceState();
        state.Definitions.AddRange([
            new("purchase", "Purchase request", ["Manager", "Finance"], [new("amount", "Amount", "number", true), new("supplier", "Supplier", "text", true)], 24),
            new("leave", "Leave request", ["Manager", "People"], [new("start", "Start date", "date", true), new("days", "Days", "number", true)], 24),
            new("expense", "Expense reimbursement", ["Manager", "Finance"], [new("amount", "Amount", "number", true), new("reason", "Expense details", "text", true)], 48),
            new("access", "IT access request", ["Manager", "IT"], [new("system", "System", "text", true), new("reason", "Business reason", "text", true)], 24)
        ]);
        state.Submit(new() { ["workflow"] = "purchase", ["title"] = "Label printer for North Depot", ["requester"] = "Jamie Rao", ["amount"] = "480", ["supplier"] = "Kestrel Office Supply" }, now.AddDays(-2));
        state.Submit(new() { ["workflow"] = "access", ["title"] = "Reporting workspace access", ["requester"] = "Robin Chen", ["system"] = "Forecast dashboard", ["reason"] = "Monthly planning" }, now.AddHours(-6));
        state.Submit(new() { ["workflow"] = "expense", ["title"] = "Regional visit expenses", ["requester"] = "Avery Shah", ["amount"] = "120", ["reason"] = "Train tickets" }, now.AddHours(-4));
        return state;
    }

    public void Apply(string action, Dictionary<string, string> data, DateTimeOffset now)
    {
        if (Audit.Count >= 2000) throw new ProductConflict("Demo activity limit reached. Reset the workspace to continue.");
        switch (action)
        {
            case "designer": Design(data, now); break;
            case "submit": Submit(data, now); break;
            case "decision": Decide(data, now); break;
            case "resubmit": Resubmit(data, now); break;
            case "delegate": Delegate(data, now); break;
            case "escalate": Escalate(now); break;
            default: throw new ProductConflict("Unknown Flow action.");
        }
    }

    private void Design(Dictionary<string, string> data, DateTimeOffset now)
    {
        var name = data.Text("name");
        var stages = data.Text("stages", 300).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (stages.Length is < 1 or > 5 || stages.Any(x => !Roles.Contains(x)))
            throw new ProductConflict("Choose up to five approval roles from Manager, Finance, People, IT and Director.");
        if (!int.TryParse(data.Text("hours"), out var hours) || hours is < 1 or > 720)
            throw new ProductConflict("Escalation time must be between 1 and 720 hours.");
        var fields = data.Text("fields", 1000).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select((line, i) =>
            {
                var parts = line.Split('|', StringSplitOptions.TrimEntries);
                if (parts.Length != 3 || parts[0].Length is < 1 or > 60 || parts[1] is not ("text" or "number" or "date") ||
                    parts[2] is not ("required" or "optional"))
                    throw new ProductConflict("Use one field per line in the format Label | text/number/date | required/optional.");
                return new CustomField("field" + (i + 1), parts[0], parts[1], parts[2] == "required");
            }).ToArray();
        if (fields.Length is < 1 or > 12) throw new ProductConflict("Add 1 to 12 form fields.");
        var id = data.Text("id", 50, true);
        var existing = Definitions.FindIndex(x => x.Id == id);
        if (id != "" && existing < 0) throw new ProductConflict("The workflow no longer exists.");
        if (Definitions.Any(x => x.Id != id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ProductConflict("A workflow already uses that name.");
        if (existing >= 0) Definitions[existing] = new(id, name, stages, fields, hours);
        else
        {
            if (Definitions.Count >= 40) throw new ProductConflict("Workflow limit reached.");
            Definitions.Add(new(Guid.NewGuid().ToString(), name, stages, fields, hours));
        }
        Log("Workflow saved", name, now);
    }

    private void Submit(Dictionary<string, string> data, DateTimeOffset now)
    {
        var definition = Definitions.SingleOrDefault(x => x.Id == data.Text("workflow")) ?? throw new ProductConflict("Choose a workflow.");
        if (Requests.Count >= 250) throw new ProductConflict("Request limit reached.");
        var answers = new Dictionary<string, string>();
        foreach (var field in definition.Fields)
        {
            var value = data.Text(field.Key, 500, !field.Required);
            if (value.Length > 0 && field.Type == "number" && (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount < 0))
                throw new ProductConflict($"Enter a nonnegative number for {field.Label}.");
            if (value.Length > 0 && field.Type == "date" && !DateOnly.TryParseExact(value, "yyyy-MM-dd", out _))
                throw new ProductConflict($"Enter a date for {field.Label}.");
            answers[field.Label] = value;
        }
        var request = new Request($"REQ-{1001 + Requests.Count}", definition.Name, data.Text("title"), data.Text("requester"),
            "Pending", 0, definition.Stages, now.AddHours(definition.EscalationHours), definition.EscalationHours, false, answers);
        Requests.Add(request);
        Log("Request submitted", request.Id + " · " + request.Title, now, true);
    }

    private void Decide(Dictionary<string, string> data, DateTimeOffset now)
    {
        var index = FindRequest(data);
        var request = Requests[index];
        if (request.State != "Pending") throw new ProductConflict("Only pending requests can be decided.");
        var actor = data.Text("actor");
        var assigned = request.Stages[request.Step];
        var delegated = Delegations.Any(x => x.From == assigned && x.To == actor && x.Until >= now);
        if (actor != assigned && !delegated && !(request.Escalated && actor == "Director"))
            throw new ProductConflict("This simulated role is not assigned to the current approval step.");
        var decision = data.Text("decision");
        var note = data.Text("note", 500, decision == "Approve");
        var state = decision switch
        {
            "Approve" => request.Step + 1 == request.Stages.Length ? "Approved" : "Pending",
            "Reject" => "Rejected",
            "Return" => "Returned",
            _ => throw new ProductConflict("Choose approve, reject, or return.")
        };
        Requests[index] = request with
        {
            State = state, Step = decision == "Approve" && state == "Pending" ? request.Step + 1 : request.Step,
            Due = now.AddHours(request.EscalationHours), Escalated = false
        };
        Decisions.Add(new(now, request.Id, actor, decision, note));
        Log(decision, request.Id + " · " + actor, now, true);
    }

    private void Resubmit(Dictionary<string, string> data, DateTimeOffset now)
    {
        var index = FindRequest(data);
        var request = Requests[index];
        if (request.State != "Returned") throw new ProductConflict("Only returned requests can be resubmitted.");
        var note = data.Text("note", 500);
        Requests[index] = request with { State = "Pending", Step = 0, Due = now.AddHours(request.EscalationHours), Escalated = false };
        Decisions.Add(new(now, request.Id, request.Requester, "Resubmit", note));
        Log("Request resubmitted", request.Id, now, true);
    }

    private void Delegate(Dictionary<string, string> data, DateTimeOffset now)
    {
        var from = data.Text("from");
        var to = data.Text("to");
        if (from == to || !Roles.Contains(from) || !Roles.Contains(to)) throw new ProductConflict("Choose two different workflow roles.");
        if (!DateOnly.TryParseExact(data.Text("until"), "yyyy-MM-dd", out var date)) throw new ProductConflict("Choose a delegation end date.");
        var until = new DateTimeOffset(date.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        if (until < now || until > now.AddDays(90)) throw new ProductConflict("Choose a date within the next 90 days.");
        Delegations.RemoveAll(x => x.From == from);
        Delegations.Add(new(from, to, until));
        Log("Delegation saved", from + " → " + to, now, true);
    }

    private void Escalate(DateTimeOffset now)
    {
        var count = 0;
        for (var i = 0; i < Requests.Count; i++)
        {
            var request = Requests[i];
            if (request.State != "Pending" || request.Escalated || request.Due > now) continue;
            Requests[i] = request with { Escalated = true };
            Log("Escalated to Director", request.Id, now, true);
            count++;
        }
        if (count == 0) Log("Escalation check", "No overdue approvals", now);
    }

    private int FindRequest(Dictionary<string, string> data)
    {
        var index = Requests.FindIndex(x => x.Id == data.Text("request"));
        return index >= 0 ? index : throw new ProductConflict("Request was not found.");
    }

    private void Log(string action, string detail, DateTimeOffset at, bool notify = false)
    {
        Audit.Add(new(at, action, detail));
        if (notify) Notices.Add(new(at, action, detail));
    }

    public Dashboard View()
    {
        var pending = Requests.Count(x => x.State == "Pending");
        return new(
            [new("Open approvals", pending.ToString(), "Awaiting a decision"), new("Approved", Requests.Count(x => x.State == "Approved").ToString(), "Completed requests"),
             new("Workflows", Definitions.Count.ToString(), "Available forms"), new("Escalated", Requests.Count(x => x.Escalated).ToString(), "Director review")],
            new[] { "Pending", "Approved", "Rejected", "Returned" }.Select(state => new ChartDatum(state, Requests.Count(x => x.State == state))).ToArray(),
            new()
            {
                ["requests"] = Requests.AsEnumerable().Reverse().Select(x => Input.Row(x.Id, ("reference", x.Id), ("title", x.Title), ("workflow", x.Workflow),
                    ("requester", x.Requester), ("status", x.State), ("assignee", x.State == "Pending" ? x.Stages[x.Step] + (x.Escalated ? " / Director" : "") : "—"),
                    ("details", string.Join(" · ", x.Answers.Select(a => a.Key + ": " + a.Value))))).ToArray(),
                ["design"] = Definitions.Select(x => Input.Row(x.Id, ("name", x.Name), ("stages", string.Join(", ", x.Stages)), ("hours", x.EscalationHours.ToString()),
                    ("fields", string.Join("\n", x.Fields.Select(f => $"{f.Label} | {f.Type} | {(f.Required ? "required" : "optional")}"))))).ToArray(),
                ["decisions"] = Decisions.AsEnumerable().Reverse().Select((x, i) => Input.Row(i.ToString(), ("reference", x.RequestId), ("actor", x.Actor), ("action", x.Action), ("details", x.Note), ("when", x.At.ToString("u")))).ToArray(),
                ["delegations"] = Delegations.Select(x => Input.Row(x.From, ("from", x.From), ("to", x.To), ("when", x.Until.ToString("yyyy-MM-dd")))).ToArray(),
                ["notifications"] = ActivityRows(Notices),
                ["audit"] = ActivityRows(Audit)
            },
            new()
            {
                ["workflow"] = Definitions.Select(x => new Option(x.Id, x.Name)).ToArray(),
                ["request"] = Requests.Select(x => new Option(x.Id, x.Id + " · " + x.Title)).ToArray(),
                ["role"] = Roles.Select(x => new Option(x, x)).ToArray()
            },
            Definitions.ToDictionary(x => x.Id, x => x.Fields));
    }

    private static Row[] ActivityRows(List<Activity> entries) => entries.AsEnumerable().Reverse()
        .Select((x, i) => Input.Row(i.ToString(), ("action", x.Action), ("details", x.Detail), ("when", x.At.ToString("u")))).ToArray();

    public string Export() => "Reference,Workflow,Title,Requester,Status\r\n" + string.Join("\r\n",
        Requests.Select(x => string.Join(',', new[] { x.Id, x.Workflow, x.Title, x.Requester, x.State }.Select(Input.Csv))));
}
