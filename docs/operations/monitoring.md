# Monitoring after release

Sources today: the store console only (crash rate, ANR, ratings, reviews). No crash vendor and no analytics are connected by design (decision 0020); a vendor decision is open (risk R-12).

| Signal | Where | How often (first 2 weeks) | Threshold | Action |
|---|---|---|---|---|
| Crash-free sessions | console | daily | < 99.5% | halt procedure |
| ANR rate | console | daily | review above the store's stated bad-behaviour limit (**verify**) | investigate |
| Ratings and reviews | console | daily | any save-loss or privacy mention | halt condition |
| Support mailbox | mailbox | daily | any report | reply, ledger entry |
| Platform changes | Android developer news | monthly | target level deadline | maintenance calendar |

After two weeks: weekly. Owner of monitoring: pending.
