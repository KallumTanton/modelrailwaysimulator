# Seven Day Pre Alpha Sprint

Absolutely. I think this is an excellent opportunity to push **RailFoundary – Model Railway Studio** towards its first real release milestone.

I've checked your current GitHub repository, and you're in a better position than you might think. You already have several architectural foundations that will make this sprint considerably easier:

- Separate definitions for railway scale and track gauge.
- An `IElectricalSystem` interface designed to accommodate alternatives to analogue DC.
- Established boundaries between simulation, presentation and UI.
- Versioned layout persistence and migration.
- An extensive automated verification suite.
- Existing scenery, landscaping, construction tools, templates, rolling stock and coupling systems.

I would treat this as a **seven-day pre-alpha release sprint**, rather than simply a week of intensive feature development.

The objective is to have a genuinely usable Windows demo in testers' hands at the end of it.

## 1. Define the release scope

**RailFoundary — Private pre-alpha**  
Proposed version: `0.1.0-prealpha.1` • Windows x64

- **Multiple scales:** OO, N, HO and O
- **Electrical simulation:** Analogue DC and digital DCC
- **Redesigned desktop UI:** Compact, intuitive and focused on the railway
- **Private distribution:** Standalone PC build, tester guide and feedback process

I'd make stability, usability and the core experience the release criteria, rather than the sheer quantity of available content.

The tester should be able to launch the game, create a layout, build a railway, run trains, save their work and return to it later without any assistance from you.

## 2. Seven-day development roadmap

| Day | Focus | Deliverable |
|---|---|---|
| Day 1 | Release foundation | Baseline verification, Windows build, architecture and sprint backlog |
| Day 2 | Multiple scales | N, HO and O catalogues, rolling stock and templates |
| Day 3 | DCC simulation | Command stations, decoders, electrical model and persistence |
| Day 4 | DCC operation and UI foundation | Multi-train control, integration testing and navigation redesign |
| Day 5 | UI overhaul | Contextual tools, catalogue improvements, onboarding and feature freeze |
| Day 6 | Quality assurance | Regression testing, bug fixing and release candidate |
| Day 7 | Pre-alpha release | Final acceptance testing, documentation and private distribution |

### Day 1 — Preparation and release foundation

Don't spend the first day coding features immediately. Spend it ensuring that the remaining six days are productive.

**Tasks:**

- Create a `release/pre-alpha-0.1.0` integration branch.
- Run all 13 existing verification suites. The most recent documented baseline is 4,441 assertions.
- Produce an initial standalone Windows x64 build.
- Verify the start menu, workshop and save/load functionality outside the Unity Editor.
- Audit the entire codebase for hardcoded OO dimensions and assumptions.
- Identify which systems will need modification for DCC.
- Create a prioritised sprint backlog.
- Configure Claude Code to understand your project architecture and conventions.

Your [existing validation documentation](https://github.com/KallumTanton/modelrailwaysimulator/blob/main/docs/validation.md) specifically notes that standalone player builds haven't been exercised as part of the documented verification run. That's why I would tackle the PC build immediately.

**End-of-day deliverable:** A known-good Windows executable and an agreed implementation plan.

### Day 2 — Multiple scales

**Proposed initial scale profiles**

| Scale | Scale ratio | Track gauge |
|---|---|---:|
| N | 1:148 | 9 mm |
| HO | 1:87 | 16.5 mm |
| OO | 1:76.2 | 16.5 mm |
| O | 1:43.5 | 32 mm |

I'd initially target British N and O standards, alongside international HO, given the game's British model railway roots. N has different regional scale ratios despite sharing a 9 mm track gauge.

#### Essential implementation

- Scale selection when creating a new layout.
- Scale-appropriate track catalogues.
- Correct physical rail widths and sleeper dimensions.
- Scale-appropriate rolling stock and wheelsets.
- Appropriate minimum curve radii.
- Compatibility validation.
- Scale-specific starter templates.
- Save/load support, including migration of existing OO layouts.
- Catalogue filtering and scale identification in the UI.

#### Suggested minimum catalogue per new scale

| Content | Quantity |
|---|---:|
| Straight track varieties | 3–5 |
| Curve radii | 3 |
| Left/right turnouts | 2 |
| Buffer stop | 1 |
| Steam locomotive | 1 |
| Diesel locomotive | 1 |
| Goods wagons | 2 |
| Passenger coach | 1 |
| Starter layout template | 1 |

You already have procedural rolling stock and track geometry, so asset creation should be relatively inexpensive.

However, **don't simply scale the entire OO track catalogue proportionally**. Track dimensions should represent their actual model railway counterparts, especially given RailFoundary's objective of being a practical planning tool.

I would also restrict new layouts to one selected scale for the pre-alpha, leaving dedicated mixed-scale layouts and narrow-gauge modelling until later.

**End-of-day deliverable:** Players can create, build, operate, save and reload layouts in all four scales.

### Day 3 — Digital Command Control

This is probably the most architecturally significant feature of the sprint.

Your existing `AnalogueDcSystem` should remain intact wherever possible, with a new implementation of `IElectricalSystem` responsible for DCC.

| Analogue DC | Digital DCC |
|---|---|
| Controller | Command station |
| ↓ | ↓ |
| Variable track voltage | Power + commands |
| ↓ | ↓ |
| Locomotive motor | Addressed decoder |
| | ↓ |
| | Locomotive motor |

The key difference is that locomotive commands are independent of the shared track power in DCC.

#### Pre-alpha DCC scope

- DCC command station placement.
- Track power on/off.
- Digital track feeders.
- DCC-equipped locomotives.
- Configurable decoder addresses.
- Independent speed and direction control.
- Multiple locomotives operating on the same powered circuit.
- Basic acceleration and deceleration.
- Emergency stop.
- Electrical fault handling.
- Persistence of digital equipment and decoder configuration.

#### Defer until after pre-alpha

- Detailed CV programming.
- Programming tracks.
- RailCom.
- Sound decoders.
- Digital accessory decoders.
- Advanced consist addressing.
- Booster districts.
- Packet-level DCC waveform simulation.

A logical simulation of DCC is sufficient for the first demo. The architecture should accommodate the more complicated behaviour later, but you don't need to implement the entire standard this week.

I'd also prevent DC and DCC supplies from being combined on the same electrical circuit.

**End-of-day deliverable:** Two independently controlled locomotives running on the same powered railway, with automated tests proving the behaviour.

### Day 4 — DCC integration and UI foundation

Complete any remaining DCC functionality and expose it to players.

- Locomotive roster.
- Decoder address configuration.
- Selectable digital throttles.
- Track power status.
- Emergency stop.
- Clear indication of DC versus DCC operation.
- DCC tutorial or sample layout.
- Save/load, undo/redo and legacy compatibility tests.

Once this is working, begin the UI foundation. Establish a consistent visual language and reusable components before changing every individual panel.

**End-of-day deliverable:** DCC is fully usable through the game UI, and the new interface shell is established.

### Day 5 — Complete the UI overhaul

You already have a compact icon rail and collapsible panels, so I wouldn't discard that architecture and start again. Instead, restructure navigation around **what the player is trying to achieve**, rather than around all the individual subsystems.

My suggested structure would be:

```text
RailFoundary                     Garage • OO • DCC
                         Undo | Redo | Save | Settings

              Build | Operate

030 • Shunter
Forward · DCC             Throttle 45%          STOP
```

*Conceptual interface direction, not a screenshot of the current game.*

#### Navigation

| Mode | Tools |
|---|---|
| **Build** | Room, baseboards, track, scenery, landscaping, power, rolling stock |
| **Operate** | Controllers, locomotive roster, signals, points, coupling, operating jobs |
| **Plan** | Measurements, clearances, construction reports, export |

#### UX improvements

- Contextual properties inspector for selected objects.
- Collapsible side panels with consistent sizing.
- Searchable catalogues with visual previews.
- Improved tooltips and shortcut discovery.
- Persistent but compact status information.
- Controller dock that adapts to DC or DCC.
- Clear placement validity feedback.
- New layout wizard.
- First-launch quick-start guidance.
- Confirmation before destructive actions.
- Consistent styling across menus and dialogs.

Underneath this, preserve the existing editing, history and simulation handlers. Avoid turning a presentation overhaul into an unnecessary simulation rewrite.

**End-of-day deliverable: Feature freeze.** From this point onwards, only accept fixes, usability improvements and release-blocking changes.

### Day 6 — Quality assurance

Use this day to deliberately try to break the game.

| Test area | Required checks |
|---|---|
| Scales | Correct geometry, snapping, catalogue filtering and operation |
| Construction | Closed loops, turnouts, fitting, undo/redo |
| Analogue DC | Independent circuits, directions, electrical faults |
| DCC | Independent locomotives, addressing, power loss, emergency stop |
| Persistence | Legacy layouts, all four scales, DC/DCC, named saves |
| UI | 720p, 1080p, 1440p, panel overflow, input conflicts |
| Performance | Small and moderately large layouts |
| Standalone | Launch, menu, gameplay, saving, quitting and restarting |

Run all the existing verification suites alongside the new ones.

Most importantly, perform a complete gameplay session using **the standalone Windows build**, not Unity's Play mode.

**End-of-day deliverable:** Release candidate 1.

### Day 7 — Private pre-alpha release

- Resolve any release-blocking issues.
- Produce the final Windows x64 build.
- Create release notes.
- Document known issues.
- Create a short tester guide.
- Confirm asset redistribution permissions.
- Archive the exact release source revision.
- Distribute the build privately to testers with signed NDAs.

**End-of-day deliverable:** `v0.1.0-prealpha.1`

---

## 3. How to make the most of Claude Pro

I would primarily use **Claude Code**, rather than the Claude chat interface, for this week.

Claude Pro includes Claude Code access, but its usage allowance is shared across Claude's different interfaces. There are both five-hour session limits and weekly limits, so it isn't unlimited development capacity. Check your account's reset schedule under Settings → Usage before beginning.

Given you already have Codex available, I would treat the two as an extended development team.

| Responsibility | Primary resource |
|---|---|
| Difficult architecture and implementation | Claude Code |
| Multi-scale refactoring | Claude Code |
| DCC simulation | Claude Code |
| UI implementation | Claude Code / Codex |
| Independent code reviews | Codex |
| Regression testing | Codex |
| Bug fixing | Both |
| Requirements and planning | ChatGPT |
| Tester documentation | ChatGPT |
| Product decisions and playtesting | You |

I'd allocate your Claude usage roughly as follows:

| Area | Suggested Claude allowance |
|---|---:|
| DCC implementation | 35% |
| UI overhaul | 30% |
| Multiple scales | 20% |
| Integration and bug fixes | 10% |
| Initial architecture audit | 5% |

These are suggested proportions of your allowance, not measured usage estimates.

#### Keep Claude's development context efficient

Your existing `AGENTS.md` is already a substantial advantage. Create a lightweight `CLAUDE.md` that points Claude towards it, rather than maintaining two separate sets of architectural instructions.

I'd include additional rules covering:

- The pre-alpha release objective.
- Preserve existing working functionality.
- Follow the Unity CLI workflow.
- Run relevant verification suites after every feature.
- Use existing architectural abstractions.
- Avoid introducing new dependencies without approval.
- Don't pursue unrelated refactoring.
- Keep changes small enough to review and revert.

Claude Code supports persistent project instructions, plan mode, context management and focused subagents. However, I would avoid excessive subagent usage on a limited Pro allowance.

#### A good first prompt for Claude Code

```text
You are working on RailFoundary – Model Railway Studio, a Unity 6 model railway planning and simulation game.

Our objective is to produce a private Windows x64 pre-alpha release within seven days.

The three primary development objectives are:

1. Implement N, HO and O scales alongside existing OO support.
2. Implement Digital Command Control (DCC) alongside the existing analogue DC simulation.
3. Overhaul the desktop UI for improved usability, consistency and reduced clutter.

Read AGENTS.md, README.md and the relevant documentation before making changes.

Perform a read-only architectural audit of the codebase and identify:

- Existing extension points for additional scales.
- Hardcoded OO-specific assumptions.
- Electrical abstractions suitable for implementing DCC.
- Required persistence changes and backwards-compatibility considerations.
- UI architecture and opportunities for reusable components.
- Existing automated verification coverage.
- Potential release blockers.

Produce a prioritised implementation plan consisting of independently testable tasks, with acceptance criteria, dependencies and risks.

Preserve the existing precision requirements, simulation behaviour and architectural boundaries. Avoid unrelated refactoring or new package dependencies.

Do not implement anything until the plan has been reviewed.
```

After that, give Claude **one well-defined task at a time**, with explicit acceptance criteria. You'll spend much less of your allowance correcting misunderstandings than if you simply ask it to implement an entire milestone.

## 4. Release readiness checklist

### Core features

- [ ] OO, N, HO and O layouts work
- [ ] All scales have functional starter templates
- [ ] Analogue DC remains functional
- [ ] DCC supports independently controlled locomotives
- [ ] Emergency stop works
- [ ] UI overhaul is complete

### Quality and compatibility

- [ ] All existing verification suites pass
- [ ] New scale and DCC tests pass
- [ ] Existing OO saves load correctly
- [ ] New saves round-trip correctly
- [ ] No known crashes or data-loss bugs
- [ ] No blocking UI or input problems

### Distribution

- [ ] Windows x64 build tested outside Unity
- [ ] Build tested on a second PC if available
- [ ] Version number displayed in-game
- [ ] Third-party asset redistribution reviewed
- [ ] Known issues and quick-start guide written
- [ ] Tester NDAs signed
- [ ] Private download and feedback channels ready

## 5. Private tester programme

I'd initially recruit **five to eight testers**, ideally with varying levels of relevant experience.

| Tester type | What they'll help validate |
|---|---|
| Experienced analogue railway modeller | DC accuracy and physical construction |
| Experienced DCC railway modeller | Digital operation and terminology |
| N or O gauge modeller | Scale-specific accuracy |
| Railway simulation enthusiast | Operating experience |
| Casual gamer | Discoverability and usability |
| Person unfamiliar with the project | First-launch experience |

Distribute a versioned ZIP containing the Windows build, quick-start guide and known issues.

For confidentiality, arrange NDAs before distributing the build and restrict download access to approved testers. The UK Intellectual Property Office provides [NDA guidance and templates](https://www.gov.uk/government/publications/non-disclosure-agreements), although having a solicitor review your eventual agreement would be sensible.

I wouldn't spend development time implementing DRM, licensing servers, authentication or telemetry for such a small private tester group.

Have testers report:

- Build version.
- Steps to reproduce an issue.
- Expected versus actual behaviour.
- Screenshots where appropriate.
- Windows version and hardware specifications.
- How intuitive they found the interface.
- What prevented them from achieving their intended layout.

In particular, ask each tester to create a railway **without you explaining how to use the game**. That will reveal far more about the UI than a guided demonstration.

## 6. Protect the deadline

If development overruns, reduce feature depth rather than postponing the entire release.

| Preserve | Cut or defer if necessary |
|---|---|
| Multi-scale support | Large scale-specific catalogues |
| Independent DCC control | Advanced decoder functionality |
| Usable interface | Animations and visual flourishes |
| Stable save/load | Additional export formats |
| Working Windows build | Installer and automatic updates |
| Tester feedback process | Automated feedback infrastructure |

My biggest recommendation is to **stop adding entirely new features after Day 5**, even if you have Claude usage remaining. Spend that allowance finding and fixing problems.

I've based this plan on your current repository documentation rather than a fresh compilation or runtime test. It is ambitious, particularly if you still have roughly two hours of hands-on development time per weekday, as you previously mentioned. The deliberately limited catalogues and DCC feature set are my proposed compromises to make the deadline achievable.

You're already well beyond the stage of having a basic railway prototype. This week should be about turning what you've built into something another person can independently pick up, understand and enjoy.