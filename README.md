# SmartAttendance — Dynamic QR Attendance Management System

ASP.NET Core MVC (.NET 10) attendance management system with rotating QR codes, ASP.NET Core Identity (Admin, Faculty, Student), Entity Framework Core + SQL Server LocalDB.

## How to Run

### 1. Normal PC-only mode (`http://localhost:5254`)
```powershell
cd "C:\Users\Adnan Anwar\source\repos\SmartAttendance\SmartAttendance"
dotnet run
```

### 2. Phone + PC Wi-Fi mode (`lan-https` profile — recommended for QR scanning)
```powershell
cd "C:\Users\Adnan Anwar\source\repos\SmartAttendance\SmartAttendance"
dotnet run --launch-profile lan-https
```
- **PC Browser:** `http://localhost:5254`
- **Phone (Google Lens / HTTP QR link):** `http://<PC-LAN-IP>:5254`
- **Phone (In-page Camera Scanner / HTTPS):** `https://<PC-LAN-IP>:7254`

### 3. Find Your PC's LAN IPv4
```powershell
ipconfig
```
Look under **Wireless LAN adapter Wi-Fi → IPv4 Address** (e.g., `192.168.1.2`). Make sure your phone and PC are on the **same Wi-Fi**.

### 4. One-Time LAN HTTPS Setup (for in-page camera)
```powershell
.\scripts\setup-lan-https.ps1
```
See [docs/PHONE_CAMERA_SETUP.md](docs/PHONE_CAMERA_SETUP.md) for detailed phone instructions.

## Folder Structure

- `Controllers/` — `AccountController`, `AdminController`, `FacultyController`, `StudentController`, `HomeController`
- `Data/` — `ApplicationDbContext` and seeders (`RoleSeeder`, `AdminSeeder`)
- `Models/` — Entities and `ViewModels/`
- `Services/` — `QrTokenService` (rotating SHA-256 tokens), `PermanentQrService` (LAN URL + PNG QR)
- `Views/` — Razor views per role + `Shared/`
- `Migrations/` — EF Core migrations
- `scripts/` — `setup-lan-https.ps1`, `smoke-test.ps1`
- `docs/` — `AUDIT_REPORT.md`, `FIX_PROGRESS.md`, `SECURITY_NOTES.md`, `DB_DIAGRAM.md`, `PHONE_CAMERA_SETUP.md`
