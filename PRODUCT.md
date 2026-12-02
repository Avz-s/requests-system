# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Two groups, weighted equally, who share one screen:

- **Handlers:** internal staff who deal with requests sent by organizations and
  employers. They find requests, check them and move their status forward,
  often several at once.
- **Managers:** people who watch the totals (by status, open requests by
  priority, open load per handler) and sometimes change a status.

Several people use the system at the same time, so a request can change under
a user between reading it and saving a change.

## Product Purpose

A request-management system built as a hiring home assignment
(`docs/assignment.pdf`, Hebrew). It lets users find, filter, sort and page
through 100,000 requests, see summaries, and change a request's status, alone
or in bulk, with a history of every change.

Success means reviewers find it simple, correct and easy to explain. Design work
aims for a calm, standard tool UI. The quality shows in correctness, complete
states (loading, empty, error, conflict) and small details, not in a
distinctive look.

## Operating Context

- Desktop browser, on the internal tool screen: one page with a summary at the
  top, then filters, then a paged table.
- The current view lives in the URL, so it can be bookmarked or shared and the
  back button works.
- The UI language is English and left to right. The data contains Hebrew (titles,
  organizations, handler names) and is shown with `dir="auto"` (Q20).
- Dates are shown and filtered in UTC; the "To" date is included.
- Reviewers run everything with `docker compose up --build` and read the code,
  the docs and the decision log (`docs/questions.md`).

## Capabilities and Constraints

- In scope: search (title or organization, 3–100 characters), filters (status,
  priority, handler or unassigned, organization, a date range on Created or
  Updated), sorting, paging (25/50/100), summaries, single status changes and
  bulk status changes (multi-select, one target status, a result per item, Q21).
- Out of scope: creating, editing or deleting requests (Q07).
- Allowed transitions: New → InProgress; InProgress → Waiting or Completed;
  Waiting → InProgress. Completed is final.
- A status change can fail with a conflict (someone else changed the request
  first). The UI must explain this and let the user reload and try again.
- The user's name is typed in and sent as `X-User-Name`; it is not
  authentication (Q04, Q25).
- All filtering, sorting, paging and aggregation run on the server; the page
  holds one page of rows.
- Stack: Angular 22 with standalone components and signals, plus Angular
  Material (Q22). Nothing is loaded from the internet at runtime (system font).

## Evidence on Hand

- 100,000 seeded requests in Hebrew and English (identical on every reset).
- No logo, brand assets, users or testimonials. Don't invent any.

## Product Principles

1. **Correct before clever:** every state is shown honestly, including
   loading, empty, error, conflict and partial bulk results.
2. **Familiar tool patterns:** standard Material controls that reviewers and
   users already know; no decoration that needs explaining.
3. **The server does the work:** the UI never pretends to know more than the
   last server answer.
4. **Easy to explain:** each screen element maps to a requirement or a
   recorded decision.

## Accessibility & Inclusion

Best effort, with no named standard: follow the Material and angular-eslint
accessibility rules already in place (labelled controls, keyboard use,
announced loading and error states). Show Hebrew data in the right direction
inside the English left-to-right UI.
