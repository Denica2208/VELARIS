# VELARIS — Ghid de Prezentare P3, Live Demo & Code Review (15 min + 10 min Q&A)

## 1. Împărțirea Timpului (15 minute total)
- **Slide-urile 1–5 (3–4 min):**
  - *Andreea:* Slide 1 (Cover), Slide 2 (Catalog Quiet Luxury Damă & Bărbați), Slide 3 (Cerințe A1–A6), Slide 5 (Bonusuri B1 & B7).
  - *Ștefan:* Slide 4 (Cerințe A7–A12), Slide 5 (Bonus B5 Cupoane), Slide 8 (Arhitectură Webhook HMAC-SHA256 & RowVersion).
- **Live Demo — Scenariul Fix cerut de profesoară (7–8 min):**
  1. **Client nou (`/Account/Register`)** — Andreea creează un cont nou (cu adresă de livrare).
  2. **Căutare + Bonus `B1`** — Andreea caută `"cashmere"`, testează o căutare fără rezultate (`"xyz123"` → empty state A2), apoi combină filtru Categorie + Preț Min/Max + Sortare și trece pe Pagina 2 arătând că filtrele rămân în URL.
  3. **Bonus `B7` (Wishlist) + `A3` (Coș & Stoc)** — Andreea dă ❤️ pe un produs, intră în `/Wishlist`, apasă **Mută în Coș**, apoi în `/Cart` încearcă să depășească stocul (arată alerta roșie de respingere) și face Logout → Login ca să dovedească persistența coșului.
  4. **Checkout (`A5`) + Bonus `B5` (Cupoane)** — În `/Checkout`, schimbă curierul Fan Courier vs DPD Express, testează codul expirat **`EXPIRED25`** (respins!) și apoi aplică **`VELARIS10`** (-10%).
  5. **Plată Stripe Sandbox (`A6` & `A7`)** — Ștefan preia:
     - Apasă mai întâi **Card Respins (`4000 0000 0000 0002`)** → arată eroarea de card respins, statusul rămâne `New (Unpaid)`, stocul NU scade.
     - Apasă apoi **Card Aprobat (`4242 4242 4242 4242`)** → webhook-ul semnat HMAC-SHA256 trece comanda în **`Paid`**, scade stocul atomic și afișează `VEL-2026-XXXX` pe `/Confirmation` și în `/Account/Orders` (`A8`).
  6. **Securitate RBAC (`A10`) + Admin Dashboard (`A9`)** — Ștefan:
     - Din contul de client încearcă manual `/Admin` → primește **HTTP 403 Acces Interzis** (`/Account/AccessDenied`).
     - Se loghează cu `admin@velaris.com` / `AdminPass123!`, deschide `/Admin`:
       - În `/Admin/Orders`: filtrează după `Paid`, găsește comanda nouă și o trece `Paid → Shipped → Delivered`.
       - În `/Admin/Products` & `/Admin/Categories`: arată CRUD produse cu **upload imagine** și CRUD categorii.
       - În `/Admin/Coupons`: arată utilizările incrementate la `VELARIS10`.
  7. **Responsive 360px (`A11`) + Teste Live (`A12`)** — Andreea arată DevTools la `360px` (zero overflow), Ștefan rulează în terminal:
     ```powershell
     dotnet test tests/Velaris.Tests/Velaris.Tests.csproj
     ```
     *(17 / 17 Passed!)*
- **Slide-urile 10–12 (2–3 min):** Contribuții GitHub (`PR #1` Andreea + `PR #2` Ștefan) & Retrospectivă.

---

## 2. Top 10 Întrebări de Code Review (pentru AMÂNDOI)

1. **„De ce nu marcați comanda `Paid` direct la redirect-ul din browser?” (`A6`)**
   - *Răspuns:* Un utilizator ar putea accesa direct URL-ul `/Confirmation` fără să fi plătit. În `StripeWebhookService.cs`, comanda devine `Paid` **exclusiv** după ce serverul verifică semnătura criptografică **HMAC-SHA256** (`Stripe-Signature`) a evenimentului `checkout.session.completed` folosind `CryptographicOperations.FixedTimeEquals`.
2. **„Ce se întâmplă dacă Stripe trimite același webhook de două ori?” (`A6`)**
   - *Răspuns:* Avem gardă de **idempotență** în `StripeWebhookService.ProcessWebhookAsync`: dacă `order.Status` este deja `Paid` / `Shipped` / `Delivered`, returnăm `200 OK` imediat fără să mai scădem stocul a doua oară (testat automat în `T13`).
3. **„Cum preveniți să cumpere doi clienți simultan ultima bucată din stoc?” (`A7`)**
   - *Răspuns:* Folosim **optimistic concurrency locking** pe `Product.RowVersion` configurat cu `.IsConcurrencyToken().ValueGeneratedNever()` în `VelarisDbContext`. La fiecare `SaveChangesAsync()`, generăm un nou token `Guid.NewGuid().ToByteArray()`, astfel încât SQL-ul generat verifică `WHERE Id = @id AND RowVersion = @original`. Al doilea client primește `DbUpdateConcurrencyException`, iar `InventoryService` face rollback atomic în tranzacție (testat în `T11` și `T12`).
4. **„Cum demonstrezi că `/Admin` nu este doar ascuns din butonul din header?” (`A10`)**
   - *Răspuns:* Fiecare clasă PageModel din `Pages/Admin/` (`IndexModel`, `ProductsModel`, `CategoriesModel`, `OrdersModel`, `CouponsModel`) are atributul server-side `[Authorize(Roles = "Admin")]`, verificat și automat prin reflection în testul `T16`. Un client normal care accesează direct URL-ul primește redirect la `/Account/AccessDenied`.
5. **„Cum preveniți SQL Injection și CSRF?” (`A10`)**
   - *Răspuns:* Toate interogările folosesc **EF Core LINQ parametrizat** (zero concatenări SQL cu input de la utilizator), iar ASP.NET Core Razor Pages generează și validează automat **Anti-Forgery CSRF Tokens** pe toate formularele `method="post"`.
6. **„Cum persistă coșul unui utilizator și ce se întâmplă când se loghează?” (`A3`)**
   - *Răspuns:* În `CartService.cs`, vizitatorii neautentificați primesc un cookie HttpOnly `Velaris.CartSession` asociat cu rândurile `CartItems` din SQLite. La login sau register (`Login.cshtml.cs` / `Register.cshtml.cs`), apelăm `MergeGuestCartToUserAsync`, care mută articolele pe `UserId` și le combină fără a depăși `StockLevel`.
7. **„Cum recalculați totalul coșului și al cuponului?” (`A3`, `B5`)**
   - *Răspuns:* Niciodată nu avem încredere în prețuri venite din frontend/JS. În `Checkout.cshtml.cs`, prețurile se citesc direct din `Products` în SQLite, iar `CouponService.ValidateAndCalculateDiscountAsync` validează server-side `IsActive`, `ExpiresAt`, `MaxUses` și `MinOrderAmount`.
8. **„Cum păstrați filtrele active când treceți la pagina 2 din catalog?” (`B1`)**
   - *Răspuns:* În `Index.cshtml.cs`, metoda `GetPageUrl(int pageNumber)` reconstruiește query string-ul păstrând `category`, `search`, `minPrice`, `maxPrice`, `inStock` și `sort` alături de `p={pageNumber}`.
9. **„Cum funcționează state-machine-ul de comenzi din Admin?” (`A9`)**
   - *Răspuns:* `OrderWorkflowService.cs` definește tranzițiile valide (`New → Paid/Cancelled`, `Paid → Shipped/Cancelled`, `Shipped → Delivered`). Tranzițiile invalide (ex. `Delivered → New`) sunt blocate, iar anularea unei comenzi plătite apelează `InventoryService.RestoreStockForOrderAsync` pentru a pune produsele înapoi în stoc.
10. **„Cum funcționează testele automate fără să strice baza de date reală?” (`A12`)**
    - *Răspuns:* În `tests/Velaris.Tests/VelarisBackendTests.cs`, fiecare test creează o conexiune izolată `new SqliteConnection("DataSource=:memory:")`, inițializează schema cu `DbInitializer.Initialize(context)` și rulează tranzacții SQLite reale.
