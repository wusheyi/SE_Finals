using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WebApp.Models;

namespace WebApp.Data;

/// <summary>資料庫初始化種子程式（自動建立測試帳號與高科大五大校區場地時段）</summary>
public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var settings = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var adminPassword = settings["AuthOptions:DemoAdminPassword"];
        if (!string.IsNullOrEmpty(adminPassword)
            && (adminPassword.Length < 12 || adminPassword == DemoAccounts.DefaultAdminPassword))
        {
            throw new InvalidOperationException("場地管理員的初始化密碼須至少 12 個字元，且須與測試密碼不同。");
        }

        // 自動套用尚未執行的 Migration，確保啟動即具備最新資料表結構
        await context.Database.MigrateAsync();

        // 1. 建立測試帳號（2 位學生 + 1 位場地管理員）
        if (!await context.Users.AnyAsync())
        {
            var student1 = new User
            {
                StudentId = "C112156001",
                DisplayName = "王小明",
                Role = UserRole.Student,
                CampusCoins = 500,
                CreditScore = 100
            };
            student1.PasswordHash = passwordHasher.HashPassword(student1, DemoAccounts.DefaultStudentPassword);

            var student2 = new User
            {
                StudentId = "C112156002",
                DisplayName = "林雅婷",
                Role = UserRole.Student,
                CampusCoins = 500,
                CreditScore = 100
            };
            student2.PasswordHash = passwordHasher.HashPassword(student2, DemoAccounts.DefaultStudentPassword);

            var admin = new User
            {
                StudentId = DemoAccounts.AdminId,
                DisplayName = "高科大場地管理員",
                Role = UserRole.Admin,
                CampusCoins = 0,
                CreditScore = 100
            };
            admin.PasswordHash = passwordHasher.HashPassword(admin, string.IsNullOrEmpty(adminPassword)
                ? DemoAccounts.DefaultAdminPassword : adminPassword);

            context.Users.AddRange(student1, student2, admin);
            await context.SaveChangesAsync();

            // 為每位學生建立初始局外裝備資料（等級 0）
            var students = new[] { student1, student2 };
            var upgrades = new List<UserUpgrade>();
            foreach (var student in students)
            {
                foreach (var upgradeType in Enum.GetValues<UpgradeType>())
                {
                    upgrades.Add(new UserUpgrade
                    {
                        UserId = student.Id,
                        UpgradeType = upgradeType,
                        Level = 0
                    });
                }
            }

            context.UserUpgrades.AddRange(upgrades);
            await context.SaveChangesAsync();
        }

        // 2. 建立高科大五大校區場地與開放／競賽時段
        if (!await context.Venues.AnyAsync())
        {
            var venues = new List<Venue>
            {
                new()
                {
                    Campus = Campus.Jiangong,
                    Category = VenueCategory.Sports,
                    Name = "建工羽球場 A 場",
                    Location = "中正堂 2F 東側",
                    Capacity = 8,
                    Description = "標準木質地板羽球場，配備 LED 防眩燈光，晚間熱門搶手時段。"
                },
                new()
                {
                    Campus = Campus.Jiangong,
                    Category = VenueCategory.Sports,
                    Name = "建工羽球場 B 場",
                    Location = "中正堂 2F 西側",
                    Capacity = 8,
                    Description = "標準羽球雙打場地，提供球網與記分板借用。"
                },
                new()
                {
                    Campus = Campus.Jiangong,
                    Category = VenueCategory.DiscussionRoom,
                    Name = "建工圖書館 3F 討論室 301",
                    Location = "建工圖書館 3F",
                    Capacity = 10,
                    Description = "配備 65 吋投影螢幕、白板與高速 Wi-Fi，適合期末專題小組討論。"
                },
                new()
                {
                    Campus = Campus.Jiangong,
                    Category = VenueCategory.AuditoriumClassroom,
                    Name = "育賢樓 302 社團研討教室",
                    Location = "育賢樓 3F",
                    Capacity = 45,
                    Description = "配備單槍投影機與無線麥克風，適合社團社課與小型講座。"
                },
                new()
                {
                    Campus = Campus.Yanchao,
                    Category = VenueCategory.AuditoriumClassroom,
                    Name = "燕巢國際演講廳",
                    Location = "管理學院一館 1F",
                    Capacity = 180,
                    Description = "階梯式大型演講廳，配備雙投影布幕與專業音響設備。"
                },
                new()
                {
                    Campus = Campus.Yanchao,
                    Category = VenueCategory.Sports,
                    Name = "燕巢室內籃球場",
                    Location = "燕巢體育館 1F",
                    Capacity = 20,
                    Description = "室內全場木板籃球場，設有電子計分板與空調系統。"
                },
                new()
                {
                    Campus = Campus.First,
                    Category = VenueCategory.DiscussionRoom,
                    Name = "第一圖資館 4F 創意討論室",
                    Location = "圖書資訊館 4F",
                    Capacity = 12,
                    Description = "隔音玻璃討論空間，附設無線投影與電源插座。"
                },
                new()
                {
                    Campus = Campus.First,
                    Category = VenueCategory.Sports,
                    Name = "第一活動中心室內排球場",
                    Location = "學生活動中心 1F",
                    Capacity = 16,
                    Description = "標準室內排球場地，適合系隊團練與友誼賽。"
                },
                new()
                {
                    Campus = Campus.Nanzih,
                    Category = VenueCategory.AuditoriumClassroom,
                    Name = "楠梓海天樓 402 電腦教室",
                    Location = "海天樓 4F",
                    Capacity = 60,
                    Description = "配備 60 台高規格開發主機與廣播教學系統，適合程式工作坊。"
                },
                new()
                {
                    Campus = Campus.Cijin,
                    Category = VenueCategory.DiscussionRoom,
                    Name = "旗津海事大樓多媒體討論室",
                    Location = "海事大樓 2F",
                    Capacity = 15,
                    Description = "海景多媒體會議空間，配備視訊會議鏡頭與電子白板。"
                }
            };

            context.Venues.AddRange(venues);
            await context.SaveChangesAsync();

            var today = DateTime.Today;
            var now = DateTime.Now;
            var slots = new List<VenueSlot>
            {
                // 建工羽球場 A 場：1 個開放登記 + 1 個限時競賽中
                new()
                {
                    VenueId = venues[0].Id,
                    StartTime = today.AddDays(2).AddHours(18),
                    EndTime = today.AddDays(2).AddHours(20),
                    RegistrationDeadline = today.AddDays(1).AddHours(18),
                    CompetitionStartTime = today.AddDays(1).AddHours(19),
                    CompetitionEndTime = today.AddDays(1).AddHours(21),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                new()
                {
                    VenueId = venues[0].Id,
                    StartTime = today.AddDays(1).AddHours(18),
                    EndTime = today.AddDays(1).AddHours(20),
                    RegistrationDeadline = now.AddHours(-2),
                    CompetitionStartTime = now.AddHours(-1),
                    CompetitionEndTime = now.AddHours(3),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.CompetitionActive
                },
                // 建工羽球場 B 場：開放登記
                new()
                {
                    VenueId = venues[1].Id,
                    StartTime = today.AddDays(2).AddHours(19),
                    EndTime = today.AddDays(2).AddHours(21),
                    RegistrationDeadline = today.AddDays(1).AddHours(20),
                    CompetitionStartTime = today.AddDays(1).AddHours(21),
                    CompetitionEndTime = today.AddDays(1).AddHours(23),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                // 建工圖書館 3F 討論室 301：開放登記 + 限時競賽中
                new()
                {
                    VenueId = venues[2].Id,
                    StartTime = today.AddDays(2).AddHours(13),
                    EndTime = today.AddDays(2).AddHours(16),
                    RegistrationDeadline = today.AddDays(1).AddHours(17),
                    CompetitionStartTime = today.AddDays(1).AddHours(18),
                    CompetitionEndTime = today.AddDays(1).AddHours(20),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                new()
                {
                    VenueId = venues[2].Id,
                    StartTime = today.AddDays(1).AddHours(14),
                    EndTime = today.AddDays(1).AddHours(17),
                    RegistrationDeadline = now.AddHours(-3),
                    CompetitionStartTime = now.AddHours(-1),
                    CompetitionEndTime = now.AddHours(2),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.CompetitionActive
                },
                // 育賢樓 302 社團研討教室：開放登記
                new()
                {
                    VenueId = venues[3].Id,
                    StartTime = today.AddDays(3).AddHours(18).AddMinutes(30),
                    EndTime = today.AddDays(3).AddHours(21),
                    RegistrationDeadline = today.AddDays(2).AddHours(18),
                    CompetitionStartTime = today.AddDays(2).AddHours(19),
                    CompetitionEndTime = today.AddDays(2).AddHours(21),
                    MaxAttemptsPerUser = 2,
                    Status = SlotStatus.RegistrationOpen
                },
                // 燕巢國際演講廳：開放登記
                new()
                {
                    VenueId = venues[4].Id,
                    StartTime = today.AddDays(4).AddHours(13).AddMinutes(30),
                    EndTime = today.AddDays(4).AddHours(16).AddMinutes(30),
                    RegistrationDeadline = today.AddDays(3).AddHours(12),
                    CompetitionStartTime = today.AddDays(3).AddHours(18),
                    CompetitionEndTime = today.AddDays(3).AddHours(20),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                // 燕巢室內籃球場：限時競賽中
                new()
                {
                    VenueId = venues[5].Id,
                    StartTime = today.AddDays(1).AddHours(19),
                    EndTime = today.AddDays(1).AddHours(21),
                    RegistrationDeadline = now.AddHours(-2),
                    CompetitionStartTime = now.AddMinutes(-30),
                    CompetitionEndTime = now.AddHours(2),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.CompetitionActive
                },
                // 第一圖資館 4F 創意討論室：開放登記
                new()
                {
                    VenueId = venues[6].Id,
                    StartTime = today.AddDays(2).AddHours(10),
                    EndTime = today.AddDays(2).AddHours(12),
                    RegistrationDeadline = today.AddDays(1).AddHours(20),
                    CompetitionStartTime = today.AddDays(1).AddHours(20).AddMinutes(30),
                    CompetitionEndTime = today.AddDays(1).AddHours(22),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                // 第一活動中心室內排球場：開放登記
                new()
                {
                    VenueId = venues[7].Id,
                    StartTime = today.AddDays(3).AddHours(17),
                    EndTime = today.AddDays(3).AddHours(19),
                    RegistrationDeadline = today.AddDays(2).AddHours(17),
                    CompetitionStartTime = today.AddDays(2).AddHours(18),
                    CompetitionEndTime = today.AddDays(2).AddHours(20),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                // 楠梓海天樓 402 電腦教室：開放登記 + 限時競賽中
                new()
                {
                    VenueId = venues[8].Id,
                    StartTime = today.AddDays(3).AddHours(13),
                    EndTime = today.AddDays(3).AddHours(16),
                    RegistrationDeadline = today.AddDays(2).AddHours(18),
                    CompetitionStartTime = today.AddDays(2).AddHours(19),
                    CompetitionEndTime = today.AddDays(2).AddHours(21),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                },
                new()
                {
                    VenueId = venues[8].Id,
                    StartTime = today.AddDays(1).AddHours(13),
                    EndTime = today.AddDays(1).AddHours(16),
                    RegistrationDeadline = now.AddHours(-4),
                    CompetitionStartTime = now.AddHours(-1),
                    CompetitionEndTime = now.AddHours(4),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.CompetitionActive
                },
                // 旗津海事大樓多媒體討論室：開放登記
                new()
                {
                    VenueId = venues[9].Id,
                    StartTime = today.AddDays(2).AddHours(14),
                    EndTime = today.AddDays(2).AddHours(17),
                    RegistrationDeadline = today.AddDays(1).AddHours(18),
                    CompetitionStartTime = today.AddDays(1).AddHours(19),
                    CompetitionEndTime = today.AddDays(1).AddHours(21),
                    MaxAttemptsPerUser = 3,
                    Status = SlotStatus.RegistrationOpen
                }
            };

            context.VenueSlots.AddRange(slots);
            await context.SaveChangesAsync();

            // 3. 建立數筆初始登記資料，方便 Demo 檢視已登記人數與競賽資格
            var student1 = await context.Users.FirstAsync(u => u.StudentId == "C112156001");
            var student2 = await context.Users.FirstAsync(u => u.StudentId == "C112156002");

            context.Registrations.AddRange(
                // 建工羽球場 A 場（限時競賽中）：兩位學生皆已具備參賽資格
                new Registration { VenueSlotId = slots[1].Id, UserId = student1.Id },
                new Registration { VenueSlotId = slots[1].Id, UserId = student2.Id },
                // 建工羽球場 A 場（開放登記中）：林雅婷已登記，留給王小明 Demo 點擊登記
                new Registration { VenueSlotId = slots[0].Id, UserId = student2.Id },
                // 建工圖書館 3F 討論室（限時競賽中）：王小明已具備參賽資格
                new Registration { VenueSlotId = slots[4].Id, UserId = student1.Id },
                // 楠梓海天樓電腦教室（限時競賽中）：林雅婷已具備參賽資格
                new Registration { VenueSlotId = slots[11].Id, UserId = student2.Id }
            );
            await context.SaveChangesAsync();
        }

        // 只替仍在使用種子密碼的管理員套用部署時提供的初始密碼。
        if (!string.IsNullOrEmpty(adminPassword))
        {
            var admin = await context.Users.FirstOrDefaultAsync(u => u.StudentId == DemoAccounts.AdminId && u.Role == UserRole.Admin);
            if (admin is not null && passwordHasher.VerifyHashedPassword(admin, admin.PasswordHash, DemoAccounts.DefaultAdminPassword)
                != PasswordVerificationResult.Failed)
            {
                admin.PasswordHash = passwordHasher.HashPassword(admin, adminPassword);
                await context.SaveChangesAsync();
            }
        }

        // 4. 補齊額外 2 位學生帳號與示範競賽成績，讓第三階段結算能立即展現「正取 + 候補 1/2 + 第 4 名陪跑補償」
        var extraStudents = new (string Id, string Name)[]
        {
            ("C112156003", "陳建宏"),
            ("C112156004", "張詩涵")
        };

        var addedExtra = false;
        foreach (var (studentId, displayName) in extraStudents)
        {
            if (!await context.Users.AnyAsync(u => u.StudentId == studentId))
            {
                var student = new User
                {
                    StudentId = studentId,
                    DisplayName = displayName,
                    Role = UserRole.Student,
                    CampusCoins = 500,
                    CreditScore = 100
                };
                student.PasswordHash = passwordHasher.HashPassword(student, DemoAccounts.DefaultStudentPassword);
                context.Users.Add(student);
                await context.SaveChangesAsync();

                foreach (var upgradeType in Enum.GetValues<UpgradeType>())
                {
                    context.UserUpgrades.Add(new UserUpgrade
                    {
                        UserId = student.Id,
                        UpgradeType = upgradeType,
                        Level = 0
                    });
                }
                await context.SaveChangesAsync();
                addedExtra = true;
            }
        }

        if (addedExtra)
        {
            // 為「建工羽球場 A 場」的限時競賽場次補上示範參賽分數，方便 Demo 一鍵結算展示完整四名次
            var demoCompSlot = await context.VenueSlots
                .Include(s => s.Venue)
                .Include(s => s.Registrations)
                .FirstOrDefaultAsync(s => s.Status == SlotStatus.CompetitionActive && s.Venue != null && s.Venue.Name.Contains("建工羽球場 A 場"));

            if (demoCompSlot is not null)
            {
                var s2 = await context.Users.FirstOrDefaultAsync(u => u.StudentId == "C112156002");
                var s3 = await context.Users.FirstOrDefaultAsync(u => u.StudentId == "C112156003");
                var s4 = await context.Users.FirstOrDefaultAsync(u => u.StudentId == "C112156004");

                if (s2 is not null)
                {
                    var r2 = demoCompSlot.Registrations.FirstOrDefault(r => r.UserId == s2.Id);
                    if (r2 is not null && r2.AttemptsUsed == 0)
                    {
                        r2.BestScore = 240;
                        r2.AttemptsUsed = 1;
                    }
                }

                if (s3 is not null && !demoCompSlot.Registrations.Any(r => r.UserId == s3.Id))
                {
                    context.Registrations.Add(new Registration
                    {
                        VenueSlotId = demoCompSlot.Id,
                        UserId = s3.Id,
                        BestScore = 180,
                        AttemptsUsed = 1
                    });
                }

                if (s4 is not null && !demoCompSlot.Registrations.Any(r => r.UserId == s4.Id))
                {
                    context.Registrations.Add(new Registration
                    {
                        VenueSlotId = demoCompSlot.Id,
                        UserId = s4.Id,
                        BestScore = 90,
                        AttemptsUsed = 1
                    });
                }

                await context.SaveChangesAsync();
            }
        }

        // 5. 為既有測試學生補上初始個人魚池示範資料（僅於該帳號完全尚無魚池資料時執行）
        var demoPondStudents = await context.Users
            .Where(u => u.StudentId == "C112156001" || u.StudentId == "C112156002")
            .ToListAsync();

        foreach (var student in demoPondStudents)
        {
            var hasPondData = await context.PondFishes.AnyAsync(f => f.UserId == student.Id)
                || await context.UserFoodInventories.AnyAsync(i => i.UserId == student.Id)
                || await context.UserPondDecorations.AnyAsync(d => d.UserId == student.Id);

            if (hasPondData || student.PondPoints > 0)
            {
                continue;
            }

            var nowUtc = DateTime.UtcNow;
            student.PondPoints = 360;

            context.PondFishes.AddRange(
                new PondFish
                {
                    UserId = student.Id,
                    Species = FishSpecies.FestivalRed,
                    Nickname = "祭典小紅",
                    Level = 2,
                    Experience = 15,
                    Hunger = 75,
                    SourceScore = 180,
                    CaughtAt = nowUtc.AddDays(-2),
                    LastFedAt = nowUtc.AddHours(-2),
                    HungerUpdatedAt = nowUtc.AddHours(-2)
                },
                new PondFish
                {
                    UserId = student.Id,
                    Species = FishSpecies.ChubbyRanchu,
                    Nickname = "建工胖橘",
                    Level = 3,
                    Experience = 30,
                    Hunger = 65,
                    SourceScore = 360,
                    CaughtAt = nowUtc.AddDays(-1),
                    LastFedAt = nowUtc.AddHours(-3),
                    HungerUpdatedAt = nowUtc.AddHours(-3)
                });

            context.UserFoodInventories.Add(new UserFoodInventory
            {
                UserId = student.Id,
                FoodType = FishFoodType.BasicPellets,
                Quantity = 3,
                UpdatedAt = nowUtc
            });

            context.UserPondDecorations.Add(new UserPondDecoration
            {
                UserId = student.Id,
                DecorationType = PondDecorationType.WaterPlants,
                IsEquipped = true,
                PurchasedAt = nowUtc.AddDays(-1)
            });
        }

        await context.SaveChangesAsync();
    }
}
