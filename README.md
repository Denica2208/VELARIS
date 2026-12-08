# VELARIS
### Quiet Luxury & Contemporary Capsule Atelier

**VELARIS** is a full-stack e-commerce web application developed for the **E-Commerce Semester Project, Academic Year 2026–2027**.  
Inspired by contemporary European quiet luxury tailoring and minimalist capsule wardrobes, the catalogue features **32 curated garments (16 Women + 16 Men)** across knitwear & cashmere, European linen & poplin shirts, tailored wool trousers & clean denim, and structured coats & blazers.

The platform delivers the complete end-to-end online shopping lifecycle: faceted search & sorting (`B1`), data-driven product recommendations (`B2`), verified-buyer reviews & ratings with admin moderation (`B3`), interactive Sales Dashboard (`B4`), persistent shopping cart (`A3`), customer wishlist (`B7`), user accounts with RBAC (`A4`, `A10`), multi-step checkout with promo discount coupons (`A5`, `B5`), Stripe Sandbox payment (approved & declined test cards) with HMAC-SHA256 webhook verification (`A6`), Mailtrap SMTP transactional order receipts (`B6`), atomic optimistic-concurrency inventory management (`A7`, `RowVersion`), customer order history (`A8`), a custom Admin Dashboard (`A9`), and **21 automated xUnit tests (`A12`)**.

---

## 👥 Team & Responsibilities

### **Predut Andreea-Denisa** — *Frontend Architecture & Full-Stack Developer*
**Primary responsibilities:**
- ASP.NET Core Razor Pages + Tailwind CSS storefront
- UI/UX implementation and mobile responsiveness down to 360px (`A11`)
- Product catalogue browsing, category pages, and product detail views (`A1`)
- Client-side keyword search with empty state feedback (`A2`)
- Persistent shopping cart across sessions and auth reload (`A3`)
- Multi-step checkout flow with carrier selection (`A5`)
- Stripe checkout integration and customer order history (`A8`)
- Filtered faceted search and URL state management (`B1`)
- Customer wishlist and saved items (`B7`)

### **Sapca Roman-Stefan** — *Backend Architecture & Database Developer*
**Primary responsibilities:**
- ASP.NET Core custom API layer and middleware pipeline
- SQLite relational database & Entity Framework Core (EF Core) modeling
- User registration, authentication, and role authorization (Argon2 / PBKDF2 hashing) (`A4`)
- Server-side security, anti-CSRF token enforcement, and injection guards (`A10`)
- Atomic stock management and optimistic concurrency tokens (`RowVersion`) (`A7`)
- Stripe webhook signature verification and async order payment processing (`A6`)
- Custom administration dashboard endpoints and order lifecycle transitions (`A9`)
- Automated unit and integration testing suite (`A12`)
- Server-validated discount coupon code engine (`B5`)

---

## 🛠️ Technology Stack

| Layer | Technology |
| :--- | :--- |
| **Frontend Framework** | ASP.NET Core Razor Pages & ViewComponents |
| **Styling & Design System** | Tailwind CSS (Minimalist Dark / Luxury Gold theme) |
| **Backend Core** | C# / ASP.NET Core 8.0 & 10.0 |
| **Database** | SQLite (Relational, Zero-Configuration local portability) |
| **ORM / Data Access** | Entity Framework Core (EF Core) |
| **Authentication** | ASP.NET Core Identity (Argon2 / PBKDF2, secure cookie session) |
| **Payment Gateway** | Stripe (Sandbox / Test Mode) with CLI Webhook Tunneling |
| **Email Testing** | Mailtrap SMTP Service (Transactional receipts) |
| **Automated Testing** | xUnit & Moq (In-memory EF Core integration tests) |
| **Local Environment** | .NET CLI (`dotnet run` / Docker Compose compatible) |
| **Version Control** | Git & GitHub (`main` branch, milestone tags: `P1`, `P2`, `P3`) |

> The administration panel is custom-built within the application and secured against unauthorized role access at the server middleware level (Requirement `A10`).

---

## 📦 Project Scope & Catalogue

The store features **32 SKUs** (balanced **16 Women + 16 Men**, 8 per category) with verified local editorial lookbook photography and cache-busted asset delivery (`asp-append-version="true"`):

### Product Categories:
- **Knitwear & Cashmere** (`hoodies` — 8 SKUs: cashmere crewnecks, Italian merino turtlenecks, cable-knit cardigans, knit lounge hoodies)
- **Shirts, Blouses & Tops** (`t-shirts` — 8 SKUs: 100% European linen shirts, Egyptian cotton poplin, striped Oxford shirts, Supima essentials)
- **Tailored Trousers & Denim** (`denim` — 8 SKUs: double-pleated wool trousers, wide-leg linen pants, clean straight selvedge & ecru denim)
- **Coats, Blazers & Outerwear** (`jackets` — 8 SKUs: double-faced camel wool coats, double-breasted blazers, classic belted gabardine trenches)

---

## 🎨 Brand Identity

- **Design Philosophy:** Luxury Contemporary Minimalist / Architectural Streetwear
- **Typography:**
  - *Outfit* — Headlines, brand typography and numbers
  - *Plus Jakarta Sans* — Body text, garment specifications and UI elements

### Color Palette:

| Color Token | HEX | Role |
| :--- | :--- | :--- |
| **Obsidian Onyx** | `#0D1017` | Primary background canvas |
| **Dark Slate Card** | `#141A26` | Card and modal surface background |
| **Champagne Gold** | `#E5B869` | Primary luxury accent and brand identity |
| **Honey Glow** | `#F3D39B` | Hover states and highlighted text |
| **Warm Terracotta** | `#E07A5F` | Alerts, critical flows, and badge tags |
| **Sage Green** | `#4EBA87` | Stock availability, success states, and mitigation indicators |
| **Cream Ivory** | `#F8FAFC` | Primary readable high-contrast typography |

---

## 📂 Repository Structure

```text
ProjectEC/
├── docs/
│   ├── api/                     # REST API contracts and payload specifications
│   │   ├── auth.md              # Identity, registration, login and session contract
│   │   └── catalog.md           # Catalogue listing, pagination and product detail specs
│   ├── diagrams/                # Architectural diagrams
│   │   ├── erd.md               # Database Entity-Relationship Diagram
│   │   ├── architecture.md      # Component architecture diagram
│   │   └── payment_sequence.md  # Stripe checkout & webhook sequence diagram
│   └── p2/                      # Presentation 2 Deliverables
│       ├── VELARIS_P2_Specification.pdf    # Official 8-page specification document
│       └── VELARIS_Presentation_P2.pdf     # Official 15-slide presentation deck
├── src/
│   └── Velaris.Store/           # ASP.NET Core 8 Razor Pages + Web API Application
│       ├── Controllers/         # StripeWebhookController (POST /api/stripe/webhook)
│       ├── Data/                # VelarisDbContext & DbInitializer (32 SKUs + 4 Promo Codes)
│       ├── Models/              # Domain entities (Product, Category, User, CartItem, WishlistItem, Order, OrderItem, PromoCode)
│       ├── Pages/               # Storefront, Cart, Wishlist, Checkout, Payment/Stripe, Account/Orders, Admin/*
│       ├── Services/            # CartService, WishlistService, InventoryService, CouponService, StripeWebhookService, OrderWorkflowService
│       └── wwwroot/             # Static assets & 32 editorial lookbook product photos
├── tests/
│   └── Velaris.Tests/           # 17 Automated xUnit Tests (in-memory SQLite)
├── .editorconfig                # Unified code style configuration
├── .env.example                 # Environment variables template
├── .gitignore                   # Ignore rules for build output, databases, and OS files
├── README.md                    # Project documentation (this file)
├── VELARIS_Presentation_P1.pdf  # Stage P1 approved presentation slides
├── VELARIS_Presentation_P2.pdf  # Stage P2 presentation slides (with visual diagrams & mockups)
├── VELARIS_P2_Specification.pdf # Stage P2 official 8-page frozen technical specification document
└── VELARIS_Presentation_P3.pdf  # Stage P3 final product presentation slides (12 vector slides)
```

---

## ⚡ Local Setup

### Prerequisites
- **Git**
- **.NET SDK 8.0 or 10.0+** (verify with `dotnet --version`)

### 1. Clone the repository
```bash
git clone https://github.com/Denica2208/VELARIS.git
cd VELARIS
```

### 2. Configure Environment Secrets
Copy the template configuration file:
```bash
# Windows (PowerShell)
Copy-Item .env.example .env
```
*(The `.env` file is ignored by Git and stores local database strings and Stripe sandbox keys).*

### 3. Run the Application (Single-Command Setup)
From the project root:
```bash
dotnet run --project src/Velaris.Store --launch-profile http
```
> **What happens automatically on first launch:**  
> 1. SQLite database (`velaris.db`) is automatically initialized and upgraded with all tables (`Categories`, `Products`, `Users`, `CartItems`, `WishlistItems`, `Orders`, `OrderItems`, `PromoCodes`).  
> 2. The **seed script executes**, loading all **32 garments (Women & Men)** and **4 demo promo codes**.  
> 3. Standard test accounts are provisioned automatically.

### 4. Run Automated xUnit Tests (`A12` — 21 Tests)
```bash
dotnet test tests/Velaris.Tests/Velaris.Tests.csproj
```
*(Verifies Cart & stock rejection `A3`, Wishlist `B7`, Promo Coupons `B5`, Atomic stock deduction & `RowVersion` concurrency `A7`, Stripe HMAC-SHA256 webhook valid/invalid/declined/idempotent `A6`, Order State Machine `A9`, `[Authorize(Roles="Admin")]` on all 8 Admin pages `A10`, Recommendations `B2`, Verified Reviews `B3`, Sales Analytics `B4`, and Transactional Email `B6`.)*

### 5. Open in Browser & Demo Credentials
- **Storefront:** `http://localhost:5059`
- **Admin Dashboard (`A9` & `A10`):** `http://localhost:5059/Admin`
- **Stripe Webhook Endpoint (`A6`):** `POST http://localhost:5059/api/stripe/webhook`

| Role | Email | Password |
| :--- | :--- | :--- |
| **Admin** | `admin@velaris.com` | `AdminPass123!` |
| **Customer** | `customer@velaris.com` | `CustomerPass123!` |

**Seeded Promo Codes (`B5`):** `VELARIS10` (10% off, min 100 RON), `CAPSULE20` (20% off, min 400 RON), `WELCOME50` (50 RON off, min 250 RON), `EXPIRED25` (expired — tests rejection).

---

## 📋 Task Plan and Status

**Status values:**
- `Done`: Implemented, tested, and merged into `main`
- `To do`: Scheduled for completion before Presentation 2
- `Planned`: Scheduled for execution after Presentation 2 (leading to P3)

### Presentation 2: Prototype Milestone

| No. | Task Description | Assigned To | Status |
| :---: | :--- | :---: | :---: |
| **0.1** | Agree on catalogue scope, 32 clothing SKUs, categories, and initial ERD | Andreea + Stefan | **Done** |
| **0.2** | Configure GitHub repository, branch protection rules, and issue board | Andreea | **Done** |
| **0.3** | Establish repository architecture, `.gitignore`, `.env.example`, and README | Stefan | **Done** |
| **0.4** | Initialize ASP.NET Core project, EF Core SQLite connection, and base layout | Stefan | **Done** |
| **1.1** | Create VELARIS design tokens, Tailwind palette (Gold/Onyx), Header & Footer | Andreea | **Done** |
| **1.2** | Build responsive ProductCard, catalogue grid, and category filter views (`A1`) | Andreea | **Done** |
| **1.3** | Implement product detail page with GSM badge, fit specs, and gallery | Andreea | **Done** |
| **2.1** | Define domain models (`Product`, `Category`, `User`, `CartItem`, `Order`) | Stefan | **Done** |
| **2.2** | Implement automatic SQLite database migrations and entity constraints | Stefan | **Done** |
| **2.3** | Write repeatable database seed script loading all 32 items with images | Stefan | **Done** |
| **2.4** | Implement catalogue REST API endpoints (`/api/catalog/products`) | Stefan | **Done** |
| **2.5** | Connect Razor catalog views to live SQLite database via EF Core | Andreea | **Done** |
| **3.1** | Implement ASP.NET Core Identity authentication (Argon2 / PBKDF2 hashing) (`A4`) | Stefan | **Done** |
| **3.2** | Build Register & Login views with input validation and CSRF protection (`A10`) | Andreea | **Done** |
| **3.3** | Implement role-based authorization policies (blocking customers from admin routes) | Stefan | **Done** |
| **3.4** | Connect auth state to navigation header, user profile, and session logout | Andreea | **Done** |
| **4.1** | Verify clean setup workflow on fresh clone (`dotnet run` database seed test) | Andreea + Stefan | **Done** |
| **4.2** | Test responsive mobile viewport (360px) and zero-results search state (`A11`, `A2`) | Andreea | **Done** |
| **4.3** | Compile 8-page P2 Specification PDF and 15-slide Presentation deck | Andreea + Stefan | **Done** |
| **4.4** | Merge approved milestone pull request and tag commit `P2` | Andreea + Stefan | **Done** |

---

### Presentation 3: Final Delivery Milestone (All Core + Bonus Completed ✅)

| No. | Task Description | Requirement | Assigned To | Status |
| :---: | :--- | :---: | :---: | :---: |
| **5.1** | Filtered search by price range, availability, sorting with URL persistence | `A2`, `B1` (+5p) | Andreea | **Done** |
| **5.2** | Persistent shopping cart with server-side recalculation and stock validation | `A3` | Andreea | **Done** |
| **5.3** | Customer wishlist, heart toggles, and move-to-cart functionality | `B7` (+2p) | Andreea | **Done** |
| **5.4** | Multi-step checkout flow (shipping address, 2 carrier options, order confirmation) | `A5` | Andreea | **Done** |
| **5.5** | Server-side validated discount promo code engine (`VELARIS10`, `WELCOME50`, etc.) | `B5` (+3p) | Stefan | **Done** |
| **5.6** | Stripe Sandbox payment flow and HMAC-SHA256 webhook listener (`/api/stripe/webhook`) | `A6`, `A7` | Stefan | **Done** |
| **5.7** | Atomic inventory deduction with optimistic concurrency lock (`RowVersion`) | `A7` | Stefan | **Done** |
| **5.8** | Customer order history portal (`/Account/Orders`) with live status badges | `A8` | Andreea | **Done** |
| **5.9** | Custom admin back-office (`/Admin`) for product/coupon CRUD and order state machine | `A9`, `A10` | Stefan | **Done** |
| **5.10** | Automated xUnit test suite (**21 passing tests** covering A3, A6, A7, A9, A10, B2, B3, B4, B5, B6, B7) | `A12` | Stefan | **Done** |
| **5.11** | Complete Bonus Suite: Recommendations (`B2`), Verified Reviews (`B3`), Sales Dashboard (`B4`), Mailtrap Email (`B6`) | `B2`, `B3`, `B4`, `B6` | Andreea + Stefan | **Done** |
| **5.12** | Quiet Luxury catalog refresh (32 Women & Men SKUs), responsive header hardening, PR merges, P3 Slides & `P3` tag | `A10`, `A11` | Andreea + Stefan | **Done** |

---

## 🤖 AI Tools Used

In accordance with the project guidelines, the team declares the AI tools utilized during development:
- **Claude / Gemini (Google DeepMind):** Used for architectural planning assistance, reviewing entity schema consistency, generating initial documentation drafts, and refining slide presentations.
- **Unsplash (Free License):** Sourcing high-resolution, freely licensed garment imagery for the 32 catalogue products.

---

## 👥 Authors
- **Predut Andreea-Denisa** — *Frontend Architecture & Full-Stack Developer*
- **Sapca Roman-Stefan** — *Backend Architecture & Database Developer*
