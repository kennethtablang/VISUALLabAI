# VisuaLab AI

An AI-powered interactive visualizer for computing education. Requirements live in
`materials/VisuaLab-AI-SRS.md`; the visual design is in `materials/visualab-design-handoff.zip`.

**Stack:** ASP.NET Core (.NET 10) Web API + React 19 (Vite) · EF Core on SQL Server (LocalDB in dev) · xUnit.

> The SRS specifies ASP.NET Core **MVC/Razor**. This project uses a **React** front end on an ASP.NET Core
> API instead; the server-side rules (deterministic step generators, AI Gateway, EF Core data model) are unchanged.

## Solution layout

| Project | Role |
|---|---|
| `VISUALLabAI.Domain` | Entities (Subject, TopicGroup, Topic, Scenario, Section, Enrollment, …) and role names |
| `VISUALLabAI.Application` | Step contract (`IStepGenerator`, `Step`, `StepSequence`), generators, catalog/section/user-admin service interfaces, join codes |
| `VISUALLabAI.Infrastructure` | `VisuaLabDbContext` (with ASP.NET Core Identity), migrations, services, catalog seed (all 133 SRS topics) |
| `VISUALLabAI.Server` | Web API host (`/api/nav`, `/api/topics`, `/api/visualize`, `/api/auth`, `/api/sections`, `/api/admin/users`); serves the SPA in production |
| `visuallabai.client` | React app: shell, sidebar, playback engine, renderers, panels |
| `tests/VISUALLabAI.Application.Tests` | xUnit tests (generators, registry, join codes) |

## Run it

**Visual Studio:** set `VISUALLabAI.Server` as the startup project and press F5. It starts the Vite dev
server (https://localhost:55000) automatically and proxies `/api` to the backend.

**CLI:**

```bash
# terminal 1: API (creates/migrates the LocalDB database and seeds the catalog on startup)
cd VISUALLabAI.Server && dotnet run --launch-profile https

# terminal 2: client
cd visuallabai.client && npm install && npm run dev
# open https://localhost:55000
```

Tests: `dotnet test`. Lint: `cd visuallabai.client && npm run lint`.

The connection string is `ConnectionStrings:VisuaLab` in `VISUALLabAI.Server/appsettings.json`.
Set `Database:MigrateOnStartup` to `false` to manage migrations yourself:

```bash
dotnet ef migrations add <Name> --project VISUALLabAI.Infrastructure --startup-project VISUALLabAI.Server --output-dir Persistence/Migrations
```

## Accounts and roles

Sign-in uses ASP.NET Core Identity with an HttpOnly cookie. State-changing requests carry an
antiforgery token (`XSRF-TOKEN` cookie → `X-XSRF-TOKEN` header); the React client handles this in `src/api/client.js`.

- **Everyone registers as a Student.** An administrator grants Instructor/Administrator under Settings → Users & Sections.
- **The first administrator** comes from `Bootstrap:Administrators`: any listed email that registers (or already
  exists) gets Administrator + Instructor. No passwords live in config. `appsettings.Development.json` lists a
  placeholder (`admin@visualab.test`); put your own email there, or better, in user secrets:

  ```bash
  cd VISUALLabAI.Server
  dotnet user-secrets set "Bootstrap:Administrators:0" "you@school.edu.ph"
  ```
- **Classes:** instructors create sections under *My Classes* and share the join code (`K7M-Q2P`), or a link
  `/register?code=K7M-Q2P`. Students enter it at registration or later.
- Lockout after 5 failed sign-ins (15 min). Sign-in/registration is rate-limited per IP
  (`RateLimits:AuthPerMinutePerIp`, default 60; a whole lab often shares one address).
- Deactivating a user or changing roles takes effect within a minute (security-stamp check).

## AI Gateway (AI tutor)

Every AI call goes through one gateway (`VISUALLabAI.Infrastructure/Ai/AiGateway.cs`). Providers and models
are rows in the database, edited under **Settings → AI Providers**, so free-tier limits can change without a
redeploy. Any OpenAI-compatible endpoint works (Gemini, Groq, OpenRouter, a lab Ollama server, …).

- **Order of a request:** cached answer → student's daily quota → routing (Auto / Fixed Model / Per Feature,
  plus the student's own model pick if allowed) → first model with a key and quota left (requests per minute
  and per day are counted per model) → on a 429 or 5xx, the next one. If nothing can answer, the tutor shows
  "AI temporarily unavailable" and the visualizer keeps working.
- **Keys never touch the database or the browser.** A provider stores only a reference such as `AiKeys:Groq`;
  the key itself goes in user secrets (development) or an environment variable (production):

  ```bash
  cd VISUALLabAI.Server
  dotnet user-secrets set "AiKeys:Gemini" "<your key>"       # https://aistudio.google.com/apikey
  dotnet user-secrets set "AiKeys:Groq" "<your key>"         # https://console.groq.com/keys
  dotnet user-secrets set "AiKeys:OpenRouter" "<your key>"   # https://openrouter.ai/settings/keys
  # production: environment variables AiKeys__Gemini, AiKeys__Groq, AiKeys__OpenRouter
  ```

  Restart the API, then press **Test** next to the provider.
- **Seeded defaults** (only when no providers exist): Gemini, Groq, OpenRouter (free) and a disabled lab
  Ollama server. Model ids and limits are starting values; check them on each provider's console, because
  free tiers change often.
- **Privacy:** names, emails, phone and student numbers are masked before a prompt leaves the server; logs
  store a pseudonymous id, never the user id. Students accept a one-time AI notice before their first question.
- Per-student limit `DailyStudentLimit` (default 30/day, cached answers are free) and the per-user request
  rate `RateLimits:AiPerMinutePerUser` (default 20/min).

## Adding a visualizer (NFR-MNT-01)

1. **Server:** add an `IStepGenerator` in `VISUALLabAI.Application/Generators/<Subject>/` (it is discovered
   automatically) plus xUnit tests.
2. **Client:** add a topic module in `visuallabai.client/src/visualizer/topics/` (Canvas renderer, legend,
   counters, input parsing/presets) and register it in `visualizer/renderers/index.js`.
3. **Data:** give the topic its `VisualizerKey` (and a default scenario) in `CatalogSeedData.cs`; the seeder
   attaches it to existing databases on the next start.

## Status

Phase 1 foundation (SRS §10):

- [x] Layered solution, EF Core data model for the catalog, migrations, full topic catalog seeded
- [x] Data-driven sidebar: subject → group → topic, search with auto-expand, remembered groups, icon rail, drawer under 992 px
- [x] Playback engine: first/prev/play/next/last, speed 0.25–4×, scrubber, keyboard shortcuts, `?step=n` deep links
- [x] Code panel (Pseudo/Java/C#) with line highlight, variables panel, template narration (`aria-live`)
- [x] Bubble Sort end to end (generator + 35 unit tests + bar renderer with design motion)
- [x] Presentation Mode (basic), AI Tutor panel in its "AI unavailable" state (GW-10)
- [x] Auth & roles (ASP.NET Core Identity): register with privacy notice, sign in/out, lockout, antiforgery, route guards
- [x] Class sections with join codes (create, regenerate, roster, join); Settings shell + Users page (roles, deactivate)
- [x] AI Gateway: provider/model registry, routing modes, fallback, RPM/RPD tracking, answer cache, student quotas,
      request log, PII masking (26 gateway tests)
- [x] AI Tutor: explain this step (AI-01, three levels), streamed questions (AI-02), model picker (AI-11), feedback
- [x] Settings → AI Providers (routing, providers in priority order, models, Test, today's stats, student preview)
- [x] Full-window layout: the canvas grows with the window and bars scale to fit
- [ ] Remaining Settings pages: General, Subjects & Topics, Prompt Templates, Usage & Logs
- [ ] AI extras: warm-up (GW-06), section pools (GW-08), Filipino answers (AI-09), audit log
- [x] Selection, Insertion, Merge and Quick Sort; Linear and Binary Search (shared array renderer, 54 generator tests)
- [x] Responsive layout: phones (drawer, compact playback, stacked forms), tablets, full-window desktop
- [x] Linear structures: stack, circular queue, singly / doubly / circular linked list (typed operations, overflow & underflow)
- [x] Trees: binary search tree (insert, search, delete incl. successor), traversals (pre/in/post with call stack, level-order with queue)
- [x] Graphs: BFS (queue, distances) and DFS (recursive, call stack), directed or undirected edge lists
- [x] Foundations: arrays & memory layout (addresses, O(1) access, O(n) shifts), recursion & the call stack (factorial, Fibonacci call tree, Towers of Hanoi)
- [x] Heap sort (max-heap drawn as a tree above the bars)
- [x] All Phase 1 (M-priority) DSA visualizers
