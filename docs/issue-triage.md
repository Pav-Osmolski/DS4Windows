# Maintaining issue history

Classify the reported problem and its established outcome. Preserve original
reports and investigation comments; add a short clarification when later
evidence changes the interpretation.

Use titles that identify the visible symptom or requested change. Include
the affected controller, connection, or feature when it narrows the report.
Start feature-request titles with `[Feature Request]`. Leave reporter-redacted
entries as written.

| Label | Meaning |
| --- | --- |
| `bug` | A reported or established failure of expected application behaviour. An open investigation need not have a confirmed root cause. |
| `enhancement` | A new feature or improvement. |
| `usability` | Confusing controls, unclear status, readability or missing guidance. Can accompany a bug or enhancement. |
| `installation` | Installation, migration, upgrades, repairs or prerequisite cleanup. |
| `question` | Questions, troubleshooting and configuration support. |
| `accessibility` | Accessibility barriers being tracked deliberately; ordinary UI reports can use `usability`. |
| `needs information` | Specific logs, steps or test results are needed to continue the investigation. |
| `unable to reproduce` | Maintainer testing has yet to reproduce the reported behaviour. Keep the original conditions and requested follow-up visible. |
| `stale` | Awaiting the requested evidence after troubleshooting guidance. Does not mean fixed. |
| `duplicate` | The same underlying report already tracked elsewhere, with an explicit canonical issue link. Similar symptoms alone are insufficient. |

Keep the closing reason and final comment accurate:

- A confirmed fix should name the published version and describe validation,
  including whether the reporter confirmed it.
- A configuration or migration resolution can be completed without claiming
  that an application bug was fixed.
- A report closed awaiting evidence should say it remains unconfirmed, retain
  the requested diagnostic information and explain when it can be reopened.
- Record follow-up functionality and its separate release when an issue spans
  more than one version. Link the relevant PRs and upstream reports explicitly.

Use a short **Historical cross-reference** comment when a related report helps
explain a symptom, follow-up fix, or release boundary. Link to the finding or
confirmed retest and describe what it established. Use GitHub's
**Relationships** controls for actual blocking dependencies.

Keep issues with different established causes separate. For example, migrated
slot settings, a missing active profile and an authenticated API connection
reset can all prevent usable output while requiring different resolutions.
