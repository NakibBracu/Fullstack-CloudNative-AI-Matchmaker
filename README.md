# Fullstack Cloud-Native AI Matchmaker

<p align="center">
  <a href="https://www.youtube.com/watch?v=kHHaPVGWOpw" title="Watch the animated walkthrough on YouTube">
    <img src="docs/images/animated-walkthrough-thumbnail.png" alt="Animated walkthrough of the whole app" width="720">
  </a>
  <br>
  <strong>▶️ <a href="https://www.youtube.com/watch?v=kHHaPVGWOpw">Watch the 5-minute animated walkthrough</a></strong> · <a href="https://www.youtube.com/watch?v=JehA6cFZuMc">full production demo</a> · <a href="https://www.youtube.com/playlist?list=PLIj4d-5UFACk">full YouTube playlist</a> · <a href="#-demo-videos">all videos</a>
  <br><br>
  🌐 <strong>Live demo:</strong> <a href="https://matchmakingcloudnative.shop">matchmakingcloudnative.shop</a> <em>(available until December 2026)</em>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet" alt=".NET 10">
  <img src="https://img.shields.io/badge/Angular-20-DD0031?logo=angular" alt="Angular 20">
  <img src="https://img.shields.io/badge/SignalR-realtime-0078D4" alt="SignalR">
  <img src="https://img.shields.io/badge/Qdrant-vector%20search-DC244C" alt="Qdrant">
  <img src="https://img.shields.io/badge/Docker-compose-2496ED?logo=docker" alt="Docker">
  <img src="https://img.shields.io/badge/release-v1.0-brightgreen" alt="v1.0">
</p>

A production-deployed matchmaking platform built with **ASP.NET Core 10** and **Angular 20**. Members get AI-ranked matches from vector search. The app also has real-time chat and presence, in-browser video calls, paid subscriptions, and a full observability stack. It all runs in Docker on a VPS, and GitHub Actions handles deployment.

---

## ✨ Key Features

| Area | What it does |
|---|---|
| 🤖 **AI Matchmaking** | Member profiles are embedded with **Google Gemini** (`gemini-embedding-001`) and stored in **Qdrant**. Matches are ranked by semantic similarity combined with hard filters. |
| 💬 **Live Chat & Presence** | **SignalR** hubs (`/hubs/message`, `/hubs/presence`) with a **Redis backplane**: instant messages, read receipts, and online/offline status that works across multiple connections. |
| 📹 **Video Calls** | Self-hosted **Jitsi Meet** secured with **JWT**. Call state (ringing, accepted, timeout) lives on the server. |
| 💳 **Payments** | **SSLCommerz** subscriptions with idempotent webhooks, **MassTransit + RabbitMQ** outbox for callbacks, **QuestPDF** vouchers, refunds, and payment history. |
| 🔐 **Security** | ASP.NET Identity, JWT with rotating refresh tokens in HttpOnly cookies, Google sign-in, MFA, email/SMS **OTP** (Redis with fallback), reCAPTCHA, risk assessment, a **Bloom filter** email check, rate limiting, and anti-clickjacking headers. |
| 🖼️ **Members & Photos** | Profiles, photo upload via **Cloudinary** (with ImageSharp processing), likes (many-to-many), filtering, and sorting. |
| 📄 **Pagination** | Two strategies, each chosen for its use case. **Offset-based** (page number + page size, with total counts) for member browsing, AI matches, likes, messages, payment history, and refunds. **Cursor-based** (`NextCursor` token) for admin photo moderation and the admin user dashboard, where data changes constantly and deep pages must stay fast and free of duplicates. |
| 🛠️ **Admin & Support** | Role-based admin panel, photo moderation, refund management, user reports, and a support-ticket status page. |
| 📊 **Observability** | **OpenTelemetry → Prometheus, Loki, Jaeger, Grafana**, with a pre-built matchmaking dashboard and custom business metrics. |
| ⏱️ **Background Jobs** | **Hangfire** recurring jobs (e.g. nightly idempotency cleanup) plus automated VPS database backups via cron and rclone. |

---

## 🎬 Demo Videos

📺 **[Full YouTube playlist](https://www.youtube.com/playlist?list=PLIj4d-5UFACk)**: every video for this project in one place.

| Video | What it covers |
|---|---|
| ▶️ **[Animated walkthrough](https://www.youtube.com/watch?v=kHHaPVGWOpw)** (~5 min) | Every feature and the key design decision behind it, shown with animated diagrams and mock screens. |
| ▶️ **[Production demo](https://www.youtube.com/watch?v=JehA6cFZuMc)** (~1h 43min) | Every feature end to end on the live site, with chapters so you can jump to any part. |
| ▶️ **Running locally** *(coming soon)* | Setting up the secrets and starting the stack with `dev.sh`, step by step. |

<!-- When a video is uploaded, replace its "**Title** *(coming soon)*" with
     "**[Title](https://www.youtube.com/watch?v=VIDEO_ID)** (~N min)". -->

---

## 🏗️ Architecture

```
            ┌──────────────────────── Nginx (TLS, reverse proxy) ────────────────────────┐
            │                                                                            │
   Angular 20 SPA  ──HTTP/WebSocket──►  ASP.NET Core 10 API  ──►  SQLite (EF Core)       │
   (Tailwind + DaisyUI)                  │  Controllers / SignalR hubs / Hangfire        │
                                         ├──► Redis      (SignalR backplane, OTP, Bloom, DataProtection)
                                         ├──► Qdrant     (profile embeddings) ◄── Gemini API
                                         ├──► RabbitMQ   (MassTransit payment events)
                                         ├──► Jitsi Meet (JWT-secured video)
                                         ├──► Cloudinary · SSLCommerz · Brevo · BulkSMS BD
                                         └──► OTel Collector ──► Prometheus · Loki · Jaeger ──► Grafana
```

## 🧰 Tech Stack

- **Backend:** .NET 10, ASP.NET Core Web API, EF Core (SQLite), ASP.NET Identity, SignalR, Hangfire, MassTransit, Polly, QuestPDF
- **Frontend:** Angular 20 (standalone components and signals), Tailwind CSS 4, DaisyUI 5
- **Data & messaging:** SQLite, Redis 8, Qdrant, RabbitMQ
- **Infrastructure:** Docker Compose, Nginx, Jitsi, GitHub Actions → VPS
- **Testing:** xUnit (`API.Tests`), Jasmine/Karma (client)

---

## 📁 Repository Layout

```
API/                   ASP.NET Core API (Controllers, SignalR, Services, Jobs, Metrics, Data)
API.Tests/             xUnit tests (AI matching, payments, presence, video calls, metrics)
client/                Angular 20 SPA
jitsi/                 Jitsi Meet compose files (dev + prod)
observability/         OTel collector, Prometheus, Loki, Grafana config and dashboards
Important-User-Guide/  ⭐ Reference guides for each major subsystem (PDF)
docs/                  Learning notes, debugging reports, slides, diagrams
docker-compose*.yml    Full stack definition (profiles: video, monitoring)
dev.sh                 One-command local stack launcher
```

---

## 🚀 Running Locally

**Prerequisites:** .NET 10 SDK, Node 20+, Angular CLI, and Docker Desktop.

1. **Start the infrastructure containers** (choose only what you need):

   ```bash
   ./dev.sh core         # Redis, RabbitMQ, Qdrant           (~250 MB RAM)
   ./dev.sh video        # + Jitsi & Nginx                   (~2.2 GB RAM)
   ./dev.sh monitoring   # + OTel, Prometheus, Loki, Grafana (~1.8 GB RAM)
   ./dev.sh all          # everything
   ./dev.sh down         # stop all
   ```

2. **Configure secrets.** Put API keys for Gemini, Cloudinary, SSLCommerz, Brevo, Google OAuth, reCAPTCHA, and Jitsi in `API/appsettings.Development.json` or in user-secrets. Never commit real keys.

3. **Run the API:**

   ```bash
   cd API
   dotnet watch
   ```

4. **Run the client:**

   ```bash
   cd client
   npm install
   ng serve
   ```

5. **Run the tests:**

   ```bash
   dotnet test API.Tests
   ```

> ⚠️ If the API connects to an unexpected database or sends no telemetry, check whether Docker `.env` variables have leaked into your terminal session.

---

## 📚 Important User Guides

The [`Important-User-Guide/`](Important-User-Guide/) folder contains in-depth references for each subsystem:

| Guide | Topic |
|---|---|
| [AI Matchmaking System](Important-User-Guide/AI%20Matchmaking%20System%20Reference.pdf) | Embeddings, Qdrant, ranking logic |
| [SignalR Live Chat System](Important-User-Guide/SignalR%20Live%20Chat%20System%20Reference.pdf) | Hubs, presence tracking, Redis backplane |
| [Jitsi Video Call System](Important-User-Guide/Jitsi%20Video%20Call%20System%20Reference.pdf) | JWT auth, server-side call state |
| [SSLCommerz Payment Flow](Important-User-Guide/SSLCommerz-Payment-Flow.pdf) | Checkout, webhooks, idempotency, vouchers |
| [Security Architecture](Important-User-Guide/Security%20Architecture%20Reference.pdf) | Auth, tokens, MFA, defense in depth |
| [OTP System & Redis Fallback](Important-User-Guide/OTP%20System%20%26%20Redis%20Fallback%20Reference.pdf) | Email/SMS OTP and resilience |
| [Bloom Filter Email Check](Important-User-Guide/Bloom%20Filter%20Email%20Check%20Reference.pdf) | Fast "email taken" lookups at scale |
| [Database Schema](Important-User-Guide/Database-Schema.pdf) | Entities and relationships |
| [Observability Story](Important-User-Guide/The%20Little%20Helpers%20Who%20Keep%20Watch%20-%20Observability%20Story.pdf) | Metrics, logs, traces, dashboards |
| [VPS Cron Job Configuration](Important-User-Guide/VPS%20Cron%20Job%20Configuration%20%26%20Fix%20Report.pdf) | Scheduled backups and maintenance |

More engineering notes, such as debugging write-ups, load-test and security reports, and architecture case studies, are in [`docs/pdf/`](docs/pdf/).

---

## 🚢 Deployment

When code is pushed to the deploy branch, GitHub Actions ([`.github/workflows/deploy.yml`](.github/workflows/deploy.yml)) connects to the VPS over SSH and rebuilds the Docker Compose stack. **Pushes go straight to production.**

---

## 👤 Author

**Nakib Rahaman**, full-stack developer (.NET · Angular · cloud-native)

I designed, built, and deployed this project end to end, from the AI matching engine and real-time features to payments, security, CI/CD, and observability on a self-managed VPS.

💬 Found a bug or have an idea? [Open an issue](../../issues). Feedback is always welcome.

⭐ If you found this project useful or interesting, consider giving it a star!
