import type { ProductConfig } from './product';
export const product: ProductConfig = {
  "name": "MAVIO Flow",
  "tagline": "Simplify processes. Accelerate decisions.",
  "summary": "Route purchase, leave, expense and IT access requests through configurable approvals.",
  "chart": "Requests by status",
  "chartsPage": "requests",
  "pages": [
    {
      "id": "requests",
      "label": "Requests",
      "icon": "◇",
      "table": "requests",
      "columns": [
        "reference",
        "title",
        "workflow",
        "requester",
        "status",
        "assignee",
        "details"
      ],
      "forms": [
        {
          "action": "submit",
          "label": "Submit request",
          "fields": [
            {
              "key": "workflow",
              "label": "Workflow",
              "type": "select",
              "source": "workflow"
            },
            {
              "key": "title",
              "label": "Request title",
              "type": "text"
            },
            {
              "key": "requester",
              "label": "Requester",
              "type": "text"
            }
          ],
          "dynamic": true
        }
      ]
    },
    {
      "id": "approvals",
      "label": "Approvals",
      "icon": "✓",
      "table": "requests",
      "columns": [
        "reference",
        "title",
        "status",
        "assignee"
      ],
      "forms": [
        {
          "action": "decision",
          "label": "Record decision",
          "fields": [
            {
              "key": "request",
              "label": "Request",
              "type": "select",
              "source": "request"
            },
            {
              "key": "actor",
              "label": "Act as demo role",
              "type": "select",
              "source": "role"
            },
            {
              "key": "decision",
              "label": "Decision",
              "type": "select",
              "values": [
                "Approve",
                "Reject",
                "Return"
              ]
            },
            {
              "key": "note",
              "label": "Decision note",
              "type": "textarea",
              "optional": true
            }
          ]
        },
        {
          "action": "resubmit",
          "label": "Resubmit returned request",
          "fields": [
            {
              "key": "request",
              "label": "Request",
              "type": "select",
              "source": "request"
            },
            {
              "key": "note",
              "label": "Revision notes",
              "type": "textarea"
            }
          ]
        }
      ]
    },
    {
      "id": "designer",
      "label": "Workflow designer",
      "icon": "▦",
      "table": "design",
      "columns": [
        "name",
        "stages",
        "hours",
        "fields"
      ],
      "forms": [
        {
          "action": "designer",
          "label": "Save workflow",
          "fields": [
            {
              "key": "name",
              "label": "Workflow name",
              "type": "text"
            },
            {
              "key": "stages",
              "label": "Ordered approval roles",
              "type": "text"
            },
            {
              "key": "hours",
              "label": "Escalation hours",
              "type": "number"
            },
            {
              "key": "fields",
              "label": "Field definitions",
              "type": "textarea",
              "hint": "One per line: Label | text/number/date | required/optional"
            }
          ],
          "editable": true
        }
      ]
    },
    {
      "id": "delegation",
      "label": "Delegation & escalation",
      "icon": "⇄",
      "table": "delegations",
      "columns": [
        "from",
        "to",
        "when"
      ],
      "forms": [
        {
          "action": "delegate",
          "label": "Assign delegate",
          "fields": [
            {
              "key": "from",
              "label": "Approver role",
              "type": "select",
              "source": "role"
            },
            {
              "key": "to",
              "label": "Delegate role",
              "type": "select",
              "source": "role"
            },
            {
              "key": "until",
              "label": "Through date",
              "type": "date"
            }
          ]
        },
        {
          "action": "escalate",
          "label": "Check overdue requests",
          "fields": []
        }
      ]
    },
    {
      "id": "notifications",
      "label": "Notifications",
      "icon": "◉",
      "table": "notifications",
      "columns": [
        "when",
        "action",
        "details"
      ],
      "forms": []
    },
    {
      "id": "history",
      "label": "Decision history",
      "icon": "◷",
      "table": "decisions",
      "columns": [
        "when",
        "reference",
        "actor",
        "action",
        "details"
      ],
      "forms": []
    },
    {
      "id": "reports",
      "label": "Reports",
      "icon": "▥",
      "table": "requests",
      "columns": [
        "reference",
        "workflow",
        "title",
        "status",
        "requester"
      ],
      "forms": [],
      "export": true
    },
    {
      "id": "audit",
      "label": "Audit trail",
      "icon": "≡",
      "table": "audit",
      "columns": [
        "when",
        "action",
        "details"
      ],
      "forms": []
    }
  ],
  "accent": "violet"
};
