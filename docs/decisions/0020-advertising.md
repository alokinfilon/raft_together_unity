# 0020 — Advertising (phase 28)

Status: **not decided. Default: none.** Date of this record: 2026-12-16. Owner initials: _pending_. Revisit: before any public release, or when the owner asks.

## Context
No ad library, interface, placement, text key, profile field or run phase exists. The engine's own ad, purchase, analytics and reporting services are switched off in the project settings and a test checks that.

## Options that avoid an ad library
1. Nothing. **(default)**
2. A premium price (needs decision 0019 first).
3. A single unlock (needs decision 0019 first).

## Option with an ad library
4. Rewarded or interstitial ads through one vendor, only after every entry criterion of phase 28 is recorded in `docs/`: privacy and legal review of the data it sends, consent for it as its own category, an age rating and families-policy answer, a network pass (D-12) showing the hosts, a placement list, and a way to turn it off without a release.

## Decision
No answer yet: **default: none.** `MonetizationAbsenceTests` fails on an ad package, plugin, type, engine ad service or ad text key.

## Consequences
A "yes" needs a new record, the entry criteria, a Core port with the result set (completed, skipped, unavailable, failed, timed out) and a request id, and a new estimate. Not started.

## Needs a person
Owner answer on ads; privacy owner and legal adviser for any option 4 work.
