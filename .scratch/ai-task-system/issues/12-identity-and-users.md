# How the system knows who is asking

Type: grilling
Status: open
Blocked by: 05

## Question

How is a person identified across the UI (including capture from the phone), the replicas and the Claude sessions that write on their behalf, how is each person's data kept apart, and what is the least that must be built for one user now without blocking several later?

## Provisional choice in code

2026-11-23, taken to start building; still open to change: One person per process, named by `AITASKS_PERSON`, one SQLite file per replica. Nothing signs in, so the host binds to loopback only.

2026-11-23, later: the person decided the server has no sign-in page. Cloudflare Access signs people in; the server verifies the `Cf-Access-Jwt-Assertion` token (signature against the team's keys, issuer, audience, expiry) on every request and allows listed emails. The laptop syncs with an Access service token, which may reach only the sync endpoints. Still one person per deployment: every listed email shares one database.
