# SE Finals — ASP.NET Core MVC 專案

使用 **ASP.NET Core MVC (.NET 10 LTS)**、**Entity Framework Core 10** 與 **Docker SQL Server 2022** 建置的 Web 開發環境。

## 環境需求

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（LTS）
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

確認版本：

```powershell
dotnet --version
docker --version
```

---

## 首次啟動步驟（Clone 後）

### 1. 複製本機機密設定檔

> `.env` 與 `appsettings.Development.json` 已加入 `.gitignore`，不會進版控。

**Windows (PowerShell)：**

```powershell
Copy-Item .env.example .env
Copy-Item appsettings.Development.example.json appsettings.Development.json
```

**macOS / Linux：**

```bash
cp .env.example .env
cp appsettings.Development.example.json appsettings.Development.json
```

確認 `.env` 裡的 `MSSQL_SA_PASSWORD` 與 `appsettings.Development.json` 連線字串中的 `Password` **完全一致**（須符合 SQL Server 複雜度：至少 8 碼，含大寫、小寫、數字與符號其中三種）。

### 2. 啟動 SQL Server 容器

先開啟 Docker Desktop 並等待 Engine 啟動完成，接著執行：

```powershell
docker compose up -d --wait
```

> 若本機 `1433` port 已被佔用，將 `.env` 的 `MSSQL_PORT` 與 `appsettings.Development.json` 的 `Server=localhost,1433` 同步改成 `14333`。

### 3. 還原 EF Core 工具並建立資料表

```powershell
dotnet tool restore
dotnet ef database update
```

### 4. 啟動網站

```powershell
# 開發模式（存檔自動 Hot Reload，推薦）
dotnet watch

# 或一般啟動
dotnet run
```

預設網址：`http://localhost:5038`（HTTPS 為 `https://localhost:7239`，首次使用 HTTPS 可先執行 `dotnet dev-certs https --trust`）。

---

## 日常／重開電腦後啟動

1. 開啟 **Docker Desktop**
2. 啟動資料庫與網站：
   ```powershell
   docker compose up -d --wait
   dotnet watch
   ```

---

## 登入與測試帳號

- 開發環境的登入頁可帶入種子帳號，仍須輸入密碼。`AuthOptions__EnableDemoQuickSwitch` 預設為 `false`。開發環境明確設為 `true` 後，已驗證的測試學生及社團帳號可互相切換。
- 部署至非開發環境時，系統停用種子測試密碼。可透過部署機密 `AuthOptions__DemoAdminPassword` 指定至少 12 個字元的管理員初始密碼。此設定適用於首次建立的管理員及仍使用初始測試密碼的既有管理員。

## 常用開發指令

| 用途 | 指令 |
| :--- | :--- |
| 新增 Migration | `dotnet ef migrations add <MigrationName>` |
| 套用 Migration 到資料庫 | `dotnet ef database update` |
| 建置專案檢查錯誤 | `dotnet build` |
| 查看資料庫容器狀態 | `docker compose ps` |
| 停止資料庫（保留資料） | `docker compose down` |
| 停止並清空資料庫 Volume | `docker compose down -v` |

---

## 專案結構

```text
.
├── Controllers/                        # MVC Controllers
├── Data/
│   └── ApplicationDbContext.cs         # EF Core DbContext
├── Migrations/                         # EF Core Migrations
├── Models/                             # Entity / ViewModel
├── Views/                              # Razor Views
├── wwwroot/                            # 靜態檔案
├── Program.cs                          # 應用程式進入點與 DI 設定
├── WebApp.csproj                       # 專案檔 (.NET 10)
├── docker-compose.yml                  # SQL Server 2022 容器設定
├── dotnet-tools.json                   # 本機 dotnet-ef 工具版本鎖定
├── .env.example                        # 環境變數範本
└── appsettings.Development.example.json # 開發環境連線字串範本
```
