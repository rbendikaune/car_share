\# Car sharing / rental platform — architecture handoff



> \*\*Purpose:\*\* This document captures all architectural decisions, domain models, and design rationale produced in a design session. It is intended as a starting context for Claude Code to continue with implementation, scaffolding, and prototyping.

>

> \*\*Status:\*\* Pre-implementation. All content is design/architecture — no code has been written yet.

>

> \*\*Stack assumption:\*\* .NET, DDD, microservices, Kubernetes, PostgreSQL, MassTransit, RabbitMQ.



\---



\## 1. Technology decisions



\### Message bus



\*\*Decision: MassTransit + RabbitMQ\*\*



\- MassTransit is the bus abstraction (broker-agnostic)

\- RabbitMQ as initial transport (Helm chart on K8s, swap-friendly later)

\- EF Core outbox pattern via MassTransit for transactional messaging

\- Evaluate NServiceBus later if budget allows for the monitoring tooling



\*\*Key patterns in use:\*\*



\- Pub/sub for domain events

\- Request/response for synchronous queries across services

\- Saga (state machine) for multi-step processes with compensation

\- Outbox pattern on all producers (write-side)

\- Inbox pattern on all consumers (deduplication)



\*\*Inbox pattern specifics:\*\*

\- Deduplication is per-consumer, scoped by `(consumer\_name, message\_id)`

\- Inbox insert and business logic in the same database transaction

\- MassTransit EF Core inbox handles this automatically

\- Cleanup job required — configure retention window explicitly per service

\- Works alongside the outbox: outbox = guaranteed publish, inbox = guaranteed consume



\---



\## 2. Bounded context map



Seven bounded contexts identified:



```

Identity \& Customer      Fleet Management         Leasing

&#x20;    │                        │                      │

&#x20;    └──────────────┬──────────┘                     │

&#x20;                   ▼                                 │

&#x20;           Booking \& Rental  ◄────────────────────── ┘

&#x20;           (core domain)

&#x20;                │    │    │

&#x20;        ┌───────┘    │    └────────┐

&#x20;        ▼            ▼            ▼

&#x20;   Telematics    Payment      Notifications

&#x20;        │

&#x20;        ▼

&#x20; Damage \& Inspection

```



\*\*Context relationships:\*\*

\- `Booking \& Rental` is the core domain — invest most modelling effort here

\- `Identity`, `Fleet`, `Leasing` are upstream (provide capability)

\- `Payment`, `Telematics`, `Damage \& Inspection`, `Notifications` are downstream (react)

\- All cross-context reads go through an Anti-Corruption Layer (ACL)

\- Events flow async over the bus; ACL queries are synchronous read-only



\---



\## 3. Bounded context: Booking \& Rental



\### Key design decision: two separate aggregates



`Booking` and `Rental` are \*\*not\*\* one aggregate. They have different lifecycles:



\- `Booking` = customer intent. Enforces availability, pricing, eligibility rules.

\- `Rental` = active physical contract. Enforces vehicle state, odometer, access tokens.



\### Booking aggregate



```

Booking (aggregate root)

├── RentalPeriod          (value object — start/end datetime)

├── VehicleSelection      (value object — category, not specific car)

├── DriverInfo            (value object)

├── PricingSnapshot       (value object — immutable at booking time)

├── Channel               (app / kiosk / B2B)

└── Extras                (GPS, insurance, child seat…)

```



\### Rental aggregate



```

Rental (aggregate root)

├── AccessToken           (keyless entry, issued at T-minus)

├── OdometerReading       (start + end)

├── FuelLevel             (value object)

├── Extension             (0..N period changes)

├── LateReturn            (policy + fee)

└── HandoverNote          (pre/post condition photos/remarks)

```



\### Booking state machine



```

Draft → Confirmed → \[PreAssigned at T-minus] → Active → PendingReturn → Completed

&#x20;                                                                       → LateReturn → Completed (fee charged)

&#x20;        └─ Cancelled (any time before Active)

&#x20;        └─ Expired (no-show timer — saga-managed)

```



\### Domain events emitted



```

BookingCreated, BookingConfirmed, BookingCancelled, BookingExpired

RentalStarted, RentalExtended, RentalEnded, LateReturnDetected

AccessTokenIssued

```



\### External context integrations (ACL reads)



| Dependency | What is read |

|---|---|

| Identity | Customer reference, driver licence validity |

| Fleet | Availability check for category + hub + period |

| Payment | Payment method auth status |

| Telematics | Access token issuance, vehicle state at pickup |



\---



\## 4. Bounded context: Pricing



\### Design decision: separate bounded context



Pricing is \*\*not\*\* a subdomain of Booking. It has its own lifecycle, its own domain experts, and its own regulatory concerns (auditability, transparency laws).



\*\*Two pricing contexts:\*\*

\- `Rental Pricing` — rate cards, discounts, surcharges

\- `Insurance Pricing` — coverage products, excess waiver rules



Both produce a `PriceCalculation` value object consumed by Booking via ACL.



\### RateCard — three-tier hierarchy



```

Corporate (base rates)

&#x20;   └── Region (overrides + seasonal rules + tax config)

&#x20;           └── Location (overrides + surcharges + local discounts + blackout dates)

```



Rules: location can only override downward. Cannot set rate above regional floor. Cannot create new rate types.



\### Rate types



\- Hourly (1h / 2h / 3h blocks)

\- Daily (per 24h)

\- Weekly (7-day block + remainder days at daily)

\- Weekend (Fri 16:00 – Sun 20:00 flat rate)

\- Long term (28+ days, special daily rate)



\### Cheapest-wins algorithm



```

1\. Resolve effective RateCard (corporate → region → location overrides)

2\. Calculate candidate price for every applicable rate type

3\. Select cheapest applicable candidate → basePrice

4\. Apply discounts in priority order (Personal > Corporate > Regional > Seasonal)

5\. Apply surcharges (always additive, never discounted)

6\. Apply tax (from region tax config)

7\. Emit PriceCalculation value object

```



\### PriceCalculation value object (stored as PricingSnapshot on Booking)



```csharp

public record PriceCalculation

{

&#x20;   public Money BasePrice { get; init; }

&#x20;   public RateType WinningRateType { get; init; }

&#x20;   public IReadOnlyList<CandidatePrice> AllCandidates { get; init; }    // all evaluated, for UI transparency

&#x20;   public IReadOnlyList<AppliedDiscount> Discounts { get; init; }

&#x20;   public IReadOnlyList<AppliedSurcharge> Surcharges { get; init; }

&#x20;   public InsuranceCalculation Insurance { get; init; }

&#x20;   public TaxBreakdown Tax { get; init; }

&#x20;   public Money TotalPayable { get; init; }

&#x20;   public RateCardVersion RateCardVersion { get; init; }                // snapshot — not a live FK

&#x20;   public DateTimeOffset CalculatedAt { get; init; }

&#x20;   public string CalculationEngineVersion { get; init; }

}

```



\*\*Critical:\*\* `RateCardVersion` is a snapshot, not a live reference. Existing bookings are never recalculated when rates change.



\### Discount stacking model



```csharp

public record DiscountPolicy

{

&#x20;   public StackingMode StackingMode { get; init; }    // FirstApplicable | Additive | BestSingle

&#x20;   public decimal MaxDiscountCap { get; init; }        // e.g. 0.30 = max 30% off

&#x20;   public IReadOnlyList<DiscountType> ExclusiveTypes { get; init; }   // e.g. Corporate never stacks

&#x20;   public IReadOnlyList<DiscountType> Priority { get; init; }

}

```



\### Important implementation notes



\- `Weekend` rate needs its own value object — timezone handling, public holidays, partial overlaps are non-trivial

\- `PricingEngine` is a stateless domain service (no aggregate) — takes `PricingRequest`, returns `PriceCalculation`

\- Separate rule management (CMS) from rule evaluation (engine) — engine is read-only

\- Build a `PricingSimulator` read model for "what if" queries before booking commits

\- Rate versioning is non-negotiable — every `RateCard` change = new version, never mutate



\---



\## 5. Bounded context: Fleet Capacity (the core of this handoff)



\### Design decision: temporal double-entry ledger



This is the highest-value context in the system. Uses a financial double-entry accounting model where:

\- The "currency" is vehicle slots (integers)

\- Every state change is an immutable ledger entry

\- Entries carry a temporal validity window (`effective\_from` / `effective\_to`)

\- The zero-sum invariant always holds: `sum of all account balances = 0`



\### The 8 accounts



| Account | Normal balance | Meaning | Can go negative? |

|---|---|---|---|

| TotalFleet | Credit | All cars assigned to this hub+category | No |

| Available | Debit | Bookable right now | Yes (overbooking) |

| Reserved | Debit | Category held by a booking, no car assigned yet | No |

| PreAssigned | Debit | Specific car locked at T-minus window | No |

| Active | Debit | Car currently on rental | No |

| PendingInspection | Debit | Returned but not yet inspection-cleared | No |

| InTransit | Debit | Moving between hubs | No |

| OutOfService | Debit | Maintenance or incident | No |



\*\*Core invariant (always holds):\*\*

```

TotalFleet = Available + Reserved + PreAssigned + Active + PendingInspection + InTransit + OutOfService

```



Rearranged: `TotalFleet − all operational accounts = 0`



`TotalFleet` is credit-normal (source). All 7 operational accounts are debit-normal.



\### Ledger entry schema



```csharp

public record CapacityEntry

{

&#x20;   public Guid EntryId { get; init; }

&#x20;   public Guid LedgerId { get; init; }               // hub + category

&#x20;   public AccountType DrAccount { get; init; }

&#x20;   public AccountType CrAccount { get; init; }

&#x20;   public int Quantity { get; init; }

&#x20;   public DateTimeOffset EffectiveFrom { get; init; }

&#x20;   public DateTimeOffset EffectiveTo { get; init; }  // 9999 = open-ended

&#x20;   public DateTimeOffset? OriginalDeadline { get; init; }  // IMMUTABLE — never updated even on extension

&#x20;   public DateTimeOffset? ClosedAt { get; init; }    // null = entry still in effect

&#x20;   public EntryType EntryType { get; init; }

&#x20;   public string ReferenceId { get; init; }          // BookingId / RentalId / etc.

&#x20;   public DateTimeOffset RecordedAt { get; init; }   // wall clock — audit

&#x20;   public string RecordedBy { get; init; }

&#x20;   public Guid? CorrectionOf { get; init; }          // points to superseded entry

&#x20;   public string? CorrectionReason { get; init; }    // required if CorrectionOf is set

}

```



\### Entry types enum



```csharp

public enum EntryType

{

&#x20;   FleetGrowth,        // new car added to hub

&#x20;   Booking,            // customer booking created

&#x20;   PreAssignment,      // T-minus vehicle lock

&#x20;   RentalStart,        // customer picks up car

&#x20;   RentalEnd,          // customer returns car

&#x20;   Extension,          // rental period extended

&#x20;   Cancellation,       // booking cancelled

&#x20;   PlannedService,     // scheduled maintenance

&#x20;   Incident,           // crash / breakdown mid-rental

&#x20;   InspectionClear,    // post-return inspection passed

&#x20;   TransferOut,        // car departing source hub

&#x20;   TransferFleetExit,  // TotalFleet moves from source hub on transfer complete

&#x20;   TransferIn,         // car arriving at destination hub

&#x20;   WriteOff,           // car permanently removed from fleet

&#x20;   Correction,         // error correction (never deletes — always reversing + new entry)

}

```



\### Three temporal states per entry



| State | `closed\_at` | `effective\_to` vs `NOW()` | Meaning |

|---|---|---|---|

| Future | null | `effective\_from > NOW()` | Not yet contributing to balance |

| Current | null | `effective\_to > NOW()` | In effect right now |

| Overdue | null | `effective\_to < NOW()` | Window passed, entry not closed — \*\*the overdue signal\*\* |

| Closed | set | any | Superseded by another entry |



\### Complete transaction reference



All transactions below keep the zero-sum invariant. Sign convention: `TotalFleet` shows as negative in running balance (credit-normal), all others positive.



| Scenario | DR account | CR account | Notes |

|---|---|---|---|

| Car added to hub | Available | TotalFleet | `effective\_to = ∞` |

| Booking created | Reserved | Available | `effective\_from/to` = rental window |

| T-minus pre-assign | PreAssigned | Reserved | Closes Reserved entry at T-minus |

| Rental starts | Active | PreAssigned | `effective\_to` = expected return |

| Rental ends on time | PendingInspection | Active | Closes Active at actual return time |

| Inspection cleared | Available | PendingInspection | Car back in pool |

| Booking cancelled | (close Reserved entry early) | — | Set `closed\_at = now` on Reserved entry |

| Rental extended | Active | Available | Extends `effective\_to` on Active entry |

| Planned service | OutOfService | Available | Future window |

| Service complete | Available | OutOfService | Closes OOS entry |

| Crash mid-rental | OutOfService | Active | `effective\_to = ∞` (unknown duration) |

| Write-off | TotalFleet | OutOfService | Car exits fleet permanently |

| Transfer departs (source) | InTransit | Available | `effective\_to = expected arrival` |

| Transfer arrives (dest leg 1) | TotalFleet (dest) | — | TotalFleet moves to dest hub |

| Transfer arrives (dest leg 2) | Available (dest) | InTransit (source) | Car enters dest pool |

| Category upgrade | Reserved (SUV ledger) | Available (SUV ledger) | Economy ledger untouched |

| Correction | (reversal entries + new correct entries) | — | Always two entries; requires `CorrectionReason` |

| Overbooking | Reserved | Available | Available goes negative — intentional |



\### Critical design rules



1\. \*\*`original\_deadline` is immutable.\*\* Extensions update `effective\_to` only. `original\_deadline` stays as the contractual return time for SLA tracking.

2\. \*\*`closed\_at` is explicit.\*\* Never infer closure from entry pairs. Required for the overdue query to be a fast index scan.

3\. \*\*Corrections never delete.\*\* Write a reversing entry (same amounts, opposite accounts) then write the correct entry. Both carry `correction\_of` pointer and `correction\_reason`.

4\. \*\*One ledger per hub per category.\*\* Never share a ledger across hubs or categories.

5\. \*\*`TotalFleet` moves on transfer completion.\*\* Not on departure. The car belongs to the source hub until leg 2 completes.

6\. \*\*Overbooking is allowed by policy.\*\* `Available < 0` is a first-class queryable state, not a constraint violation to block.



\### Overdue detection query



```sql

\-- Cars overdue right now

SELECT

&#x20;   e.reference\_id,

&#x20;   e.original\_deadline,

&#x20;   e.effective\_to                    AS extended\_deadline,

&#x20;   NOW() - e.original\_deadline       AS overdue\_by\_contract,

&#x20;   NOW() - e.effective\_to            AS overdue\_by\_extension

FROM capacity\_entries e

WHERE e.dr\_account  = 'Active'

&#x20; AND e.entry\_type  = 'RentalStart'

&#x20; AND e.effective\_to < NOW()

&#x20; AND e.closed\_at  IS NULL;

```



This is an index scan on `(dr\_account, entry\_type, effective\_to, closed\_at)`. Sub-millisecond at scale.



\### Full query library (12 queries)



```sql

\-- 1. Available right now

SELECT SUM(CASE WHEN dr\_account = 'Available' THEN quantity ELSE -quantity END) AS available

FROM capacity\_entries

WHERE ledger\_id = :lid

&#x20; AND (dr\_account = 'Available' OR cr\_account = 'Available')

&#x20; AND closed\_at IS NULL

&#x20; AND effective\_from <= NOW()

&#x20; AND effective\_to   >= NOW();



\-- 2. Available at a specific future point

SELECT SUM(CASE WHEN dr\_account = 'Available' THEN quantity ELSE -quantity END) AS available

FROM capacity\_entries

WHERE ledger\_id = :lid

&#x20; AND (dr\_account = 'Available' OR cr\_account = 'Available')

&#x20; AND closed\_at IS NULL

&#x20; AND effective\_from <= :query\_time

&#x20; AND effective\_to   >= :query\_time;



\-- 3. Cars overdue right now (see above)



\-- 4. Overdue AND blocking a subsequent booking

SELECT e.reference\_id, n.reference\_id AS next\_booking, n.effective\_from AS next\_start

FROM capacity\_entries e

JOIN capacity\_entries n

&#x20; ON  n.ledger\_id      = e.ledger\_id

&#x20; AND n.dr\_account     = 'Reserved'

&#x20; AND n.effective\_from > e.effective\_to

&#x20; AND n.closed\_at     IS NULL

WHERE e.dr\_account  = 'Active'

&#x20; AND e.effective\_to < NOW()

&#x20; AND e.closed\_at  IS NULL;



\-- 5. Overbooking exposure window (next 30 days)

SELECT effective\_from, effective\_to, SUM(net) AS net\_available

FROM (

&#x20;   SELECT effective\_from, effective\_to,

&#x20;       CASE WHEN dr\_account = 'Available' THEN quantity ELSE -quantity END AS net

&#x20;   FROM capacity\_entries

&#x20;   WHERE ledger\_id = :lid

&#x20;     AND (dr\_account = 'Available' OR cr\_account = 'Available')

&#x20;     AND closed\_at IS NULL

&#x20;     AND effective\_from BETWEEN NOW() AND NOW() + INTERVAL '30 days'

) t

GROUP BY effective\_from, effective\_to

HAVING SUM(net) < 0;



\-- 6. Cars in transit right now

SELECT reference\_id, effective\_from AS departed\_at

FROM capacity\_entries

WHERE dr\_account = 'InTransit'

&#x20; AND closed\_at IS NULL

&#x20; AND effective\_from <= NOW()

&#x20; AND effective\_to   >= NOW();



\-- 7. Cars pending inspection

SELECT reference\_id,

&#x20;   effective\_from              AS returned\_at,

&#x20;   NOW() - effective\_from      AS time\_in\_inspection

FROM capacity\_entries

WHERE dr\_account = 'PendingInspection'

&#x20; AND closed\_at IS NULL

&#x20; AND effective\_from <= NOW();



\-- 8. T-minus pre-assignments due in next 2 hours

SELECT reference\_id,

&#x20;   effective\_from              AS pickup\_time,

&#x20;   effective\_from - NOW()      AS time\_to\_pickup

FROM capacity\_entries

WHERE dr\_account = 'Reserved'

&#x20; AND closed\_at IS NULL

&#x20; AND effective\_from BETWEEN NOW() AND NOW() + INTERVAL '2 hours';



\-- 9. Capacity timeline for next 30 days (hourly)

SELECT DATE\_TRUNC('hour', gs) AS hour,

&#x20;   SUM(CASE WHEN account = 'Available' THEN qty\_signed ELSE 0 END) AS available,

&#x20;   SUM(CASE WHEN account = 'Reserved'  THEN qty\_signed ELSE 0 END) AS reserved

FROM generate\_series(NOW(), NOW() + INTERVAL '30 days', INTERVAL '1 hour') gs

CROSS JOIN (

&#x20;   SELECT dr\_account AS account, quantity AS qty\_signed, effective\_from, effective\_to

&#x20;   FROM capacity\_entries WHERE ledger\_id = :lid AND closed\_at IS NULL

&#x20;   UNION ALL

&#x20;   SELECT cr\_account, -quantity, effective\_from, effective\_to

&#x20;   FROM capacity\_entries WHERE ledger\_id = :lid AND closed\_at IS NULL

) e

WHERE e.effective\_from <= gs AND e.effective\_to >= gs

GROUP BY 1 ORDER BY 1;



\-- 10. Utilisation rate — last 30 days

SELECT

&#x20;   SUM(CASE WHEN account = 'Active'      THEN duration\_mins ELSE 0 END)

&#x20;   / SUM(CASE WHEN account = 'TotalFleet' THEN duration\_mins ELSE 0 END)

&#x20;   \* 100.0 AS utilisation\_pct

FROM v\_entry\_durations

WHERE ledger\_id    = :lid

&#x20; AND period\_start >= NOW() - INTERVAL '30 days';



\-- 11. Point-in-time balance at any past moment

SELECT account,

&#x20;   SUM(CASE WHEN dr\_account = account THEN quantity ELSE -quantity END) AS balance

FROM (

&#x20;   SELECT dr\_account AS account, quantity, effective\_from, effective\_to FROM capacity\_entries

&#x20;   WHERE ledger\_id = :lid AND closed\_at IS NULL

&#x20;   UNION ALL

&#x20;   SELECT cr\_account, quantity, effective\_from, effective\_to FROM capacity\_entries

&#x20;   WHERE ledger\_id = :lid AND closed\_at IS NULL

) t

WHERE effective\_from <= :as\_of AND effective\_to >= :as\_of

GROUP BY account;



\-- 12. Full audit trail for a booking

SELECT entry\_id, entry\_type, dr\_account, cr\_account, quantity,

&#x20;   effective\_from, effective\_to, original\_deadline,

&#x20;   recorded\_at, recorded\_by, correction\_reason

FROM capacity\_entries

WHERE reference\_id = :booking\_id

&#x20; OR correction\_of IN (

&#x20;     SELECT entry\_id FROM capacity\_entries WHERE reference\_id = :booking\_id

&#x20; )

ORDER BY recorded\_at;

```



\### Domain services



```

HubLedger (aggregate root)

&#x20;   — enforces zero-sum invariant on every write

&#x20;   — holds OverbookingPolicy (max\_threshold, alert\_at, hard\_block\_at)

&#x20;   — holds ReservationWindow (lock\_lead\_time — T-minus before pickup)



AvailabilityAdvisor (domain service, read-only)

&#x20;   — SuggestTimeAdjustments(hubId, category, requestedPeriod) → IEnumerable<AlternativePeriod>

&#x20;   — SuggestCategoryUpgrade(hubId, category, period) → IEnumerable<UpgradeSuggestion>

&#x20;   — SuggestFleetRebalance(regionId, horizon) → IEnumerable<TransferRecommendation>



HubTransferService (domain service)

&#x20;   — orchestrates two-leg transfer saga

&#x20;   — leg 1: Available → InTransit at source

&#x20;   — leg 2: InTransit closes at source, TotalFleet moves, Available credited at dest



CapacityReservationService (domain service)

&#x20;   — runs at T-minus for all upcoming bookings

&#x20;   — assigns specific vehicle, moves Reserved → PreAssigned

&#x20;   — triggers OverbookingThresholdBreached if Available < 0 after assignment



OptimizationService (domain service)

&#x20;   — queries CapacityTimeline projection

&#x20;   — produces FleetRebalanceSuggested events

&#x20;   — feeds lease context with utilisation data

```



\### Domain events emitted



```

CapacityReserved, CapacityReleased

OverbookingThresholdBreached

HubTransferRequired, HubTransferCompleted, HubTransferFailed

AvailabilityWindowChanged

CategoryUpgradeAvailable

FleetRebalanceSuggested

```



\### Storage architecture



\*\*Write side (source of truth):\*\*

\- Append-only `capacity\_entries` table

\- EventStoreDB or PostgreSQL with append-only constraint

\- Nothing is ever updated or deleted



\*\*Read side (projections — discardable and rebuildable):\*\*

\- `CapacityTimeline` — pre-aggregated hourly slots for fast dashboard queries

\- `OverbookingExposure` — negative Available windows

\- `UtilisationReport` — daily/weekly/monthly aggregates per hub per category



```sql

\-- Suggested index for overdue query (hot path)

CREATE INDEX idx\_capacity\_overdue

&#x20;   ON capacity\_entries (dr\_account, entry\_type, effective\_to, closed\_at)

&#x20;   WHERE closed\_at IS NULL;



\-- Suggested index for point-in-time balance

CREATE INDEX idx\_capacity\_temporal

&#x20;   ON capacity\_entries (ledger\_id, closed\_at, effective\_from, effective\_to);

```



\---



\## 6. Saga inventory



All sagas use MassTransit state machine pattern with EF Core persistence.



| Saga | Trigger | Steps | Compensation |

|---|---|---|---|

| BookingSaga | BookingCreated | Reserve capacity → Authorize payment → Issue access token → Send confirmation → Start no-show timer | Cancel reservation, void payment auth, revoke token |

| RentalReturnSaga | CustomerLocksCarAtReturn | Capture telematics → Trigger inspection → Settle payment | Re-open rental if telematics fails |

| LateReturnSaga | Active.effective\_to < NOW() | Notify customer → Locate vehicle → Rebook conflicted reservations → Escalate | n/a |

| DamageAssessmentSaga | InspectionReport.HasDamage | Create damage claim → Charge damage fee → Notify customer | Reverse charge if disputed, manual review |

| HubTransferSaga | OverbookingThresholdBreached OR FleetRebalanceSuggested | Leg 1 (source departs) → Leg 2 (dest receives) → Update TotalFleet | Reverse leg 1 if leg 2 fails |

| B2BOnboardingSaga | CompanyApplied | Verify registration → Credit check → KYC/AML → Create accounts → Activate | Deactivate partial account state |

| InvoiceLifecycleSaga | InvoiceCreated | Send invoice → T+30 reminder → T+45 escalation → T+60 collections | n/a |

| LeaseLifecycleSaga | LeaseContractSigned | Register vehicle → Activate insurance → Provision telematics → Annual checks (timer) → Lease expiry (timer) → End-of-lease inspection | Decommission from fleet |

| MaintenanceSaga | MaintenanceDue | Remove from pool → Cancel/rebook affected bookings → Assign service partner → Track completion → Quality check → Return to fleet | Extend service window |



\*\*Saga storage:\*\* EF Core + PostgreSQL. One saga instance per business process, correlated by relevant ID (BookingId, RentalId, etc.).



\*\*Human-in-the-loop states:\*\* Damage assessment review, credit approval. Model as explicit saga states with timeout + escalation. Do not fire-and-forget to a CMS.



\---



\## 7. Key cross-cutting concerns



\### Correlation / tracing

\- Wire OpenTelemetry before any services go to production

\- MassTransit has native OTel support — use it from day one

\- Distributed trace IDs must flow through all saga steps



\### Message versioning

\- Decide schema evolution strategy before 10+ consumers exist

\- Recommended: backward-compatible fields (new fields optional, old fields never removed)

\- Or: versioned message types (`OrderPlacedV2`) with consumer-side version routing



\### Dead letter handling

\- Define a DLQ strategy per domain, not globally

\- Poison messages need explicit handling — inbox alone does not protect against infinite retry loops



\### Service mesh vs bus resilience

\- Choose which layer owns retry/circuit breaking (Istio/Linkerd vs MassTransit middleware)

\- Do not implement both — duplicate retry logic causes silent double-processing



\### Saga versioning

\- In-flight saga instances must survive software upgrades

\- The `LeaseLifecycleSaga` spans 3 years — it will outlive multiple software versions

\- Plan saga state migration strategy before production



\---



\## 8. Suggested implementation order



\### Phase 1 — Foundation

1\. Solution structure: one project per bounded context, shared kernel for common value objects

2\. MassTransit + RabbitMQ wiring with EF Core outbox/inbox

3\. `Identity \& Customer` context (simplest, fewest dependencies)

4\. `Fleet Management` context — vehicles, categories, hubs (no ledger yet)



\### Phase 2 — Core domain

5\. `Fleet Capacity` write side — `capacity\_entries` table, `HubLedger` aggregate, all entry types

6\. `Fleet Capacity` projections — `CapacityTimeline`, `OverbookingExposure`

7\. `Booking \& Rental` context — both aggregates, state machine, core sagas

8\. `Pricing` context — `PricingEngine` domain service, `RateCard` aggregate, `PriceCalculation` value object



\### Phase 3 — Supporting contexts

9\. `Payment` context — card path first, invoice path second

10\. `Telematics` integration — access token issuance, vehicle state feed into ledger

11\. `Damage \& Inspection` context

12\. `Notifications` context



\### Phase 4 — Operations

13\. Operations dashboard (capacity ledger read models as API)

14\. `AvailabilityAdvisor` domain service feeding booking engine

15\. `Leasing` context + `LeaseLifecycleSaga`

16\. Analytics and optimisation read models



\---



\## 9. Open questions / decisions not yet made



| Question | Options | Recommendation |

|---|---|---|

| Does `Damage \& Inspection` belong inside `Fleet Management` or own context? | Merge / separate | Separate if damage claims involve legal/insurance workflows |

| Is `EV Charging` a subdomain of `Fleet` or `Telematics`? | Fleet / Telematics / own context | Own context if charge pricing is added |

| Who owns the customer's financial profile — `Identity` or `Payment`? | Identity / Payment | Payment owns credit limits and invoice terms; Identity owns basic profile |

| `Cleaning` as a separate account in the ledger? | Add account / use EntryType | Use EntryType unless cleaning and inspection have separate SLAs |

| `HandoverNote` in `Rental` or `Damage \& Inspection`? | Rental / D\&I | Lean toward D\&I if it drives damage claim workflows |

| Max rental extensions — capped or unlimited? | Business decision | Model as business rule on `Extension` entity |



\---



\## 10. Files produced in this session



| File | Description |

|---|---|

| `carsharing-architecture-handoff.md` | This document |

| `fleet-capacity-ledger.html` | Standalone interactive stakeholder presentation (11 slides, live simulation, query library, analytics) |



\---



\## 11. Prompts to continue in Claude Code



The following prompts will get you started quickly in Claude Code:



```

\# Scaffold the solution structure

Create a .NET solution for a car sharing platform with these bounded contexts as separate

class library projects: Identity, Fleet, FleetCapacity, Booking, Pricing, Payment,

Telematics, DamageInspection, Notifications, Leasing. Add a shared kernel project.

Use vertical slice architecture within each context.



\# Implement the capacity ledger write side

Implement the FleetCapacity bounded context write side from the architecture handoff.

The core is an append-only double-entry ledger with 8 accounts. Key types:

CapacityEntry record, AccountType enum, EntryType enum, HubLedger aggregate.

Use EF Core + PostgreSQL. The zero-sum invariant (TotalFleet = sum of all operational

accounts) must be enforced on every write. See handoff section 5 for full schema.



\# Scaffold MassTransit + RabbitMQ

Set up MassTransit with RabbitMQ transport, EF Core outbox and inbox, in a .NET

microservices solution on Kubernetes. Include health checks, graceful shutdown,

and OpenTelemetry wiring. Use the consumer inbox pattern for deduplication.



\# Implement the BookingSaga

Implement the BookingSaga using MassTransit state machine. Steps: reserve capacity →

authorize payment → issue access token → send confirmation → start no-show timer.

Include compensating transactions for each step. See handoff section 6 for the

full saga inventory.



\# Implement the PricingEngine

Implement the PricingEngine domain service from the handoff. It takes a PricingRequest

and returns a PriceCalculation value object. Implement the cheapest-wins algorithm

across all rate types (hourly 1/2/3h, daily, weekly, weekend, long-term).

Include the three-tier RateCard hierarchy (corporate → region → location).

See handoff section 4 for full specification.



\# Build the CapacityTimeline projection

Build the CapacityTimeline read model projection for the FleetCapacity context.

It should be rebuilable from the capacity\_entries event stream and support

fast temporal range queries. Expose it as a read-only API for the booking engine.

```

