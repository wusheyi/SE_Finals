(() => {
    "use strict";

    const root = document.getElementById("goldfishApp");
    const canvas = document.getElementById("goldfishCanvas");
    if (!root || !canvas) return;

    const ctx = canvas.getContext("2d");
    const WIDTH = canvas.width;
    const HEIGHT = canvas.height;

    const slotId = Number(root.dataset.slotId);
    const startUrl = root.dataset.startUrl;
    const submitUrl = root.dataset.submitUrl;
    const leaderboardUrl = root.dataset.leaderboardUrl;
    const antiForgeryToken = document.querySelector('#gameAntiForgeryForm input[name="__RequestVerificationToken"]')?.value ?? "";

    // HUD & Overlay DOM
    const hudTimer = document.getElementById("hudTimer");
    const hudScore = document.getElementById("hudScore");
    const hudMultiplierBadge = document.getElementById("hudMultiplierBadge");
    const hudDurabilityText = document.getElementById("hudDurabilityText");
    const hudDurabilityBar = document.getElementById("hudDurabilityBar");
    const hudRedCount = document.getElementById("hudRedCount");
    const hudRanchuCount = document.getElementById("hudRanchuCount");
    const hudKoiCount = document.getElementById("hudKoiCount");
    const hudActiveBuffs = document.getElementById("hudActiveBuffs");
    const hudAttempts = document.getElementById("hudAttempts");
    const hudBestScore = document.getElementById("hudBestScore");

    const startOverlay = document.getElementById("startOverlay");
    const startStatusHint = document.getElementById("startStatusHint");
    const btnStartGame = document.getElementById("btnStartGame");
    const perkOverlay = document.getElementById("perkOverlay");
    const perkRoundLabel = document.getElementById("perkRoundLabel");
    const perkChoicesContainer = document.getElementById("perkChoicesContainer");
    const resultOverlay = document.getElementById("resultOverlay");
    const resultBadge = document.getElementById("resultBadge");
    const resultTitle = document.getElementById("resultTitle");
    const resultMessage = document.getElementById("resultMessage");
    const resultScore = document.getElementById("resultScore");
    const resultBreakdown = document.getElementById("resultBreakdown");
    const resultPerks = document.getElementById("resultPerks");
    const btnPlayAgain = document.getElementById("btnPlayAgain");
    const btnRefreshLeaderboard = document.getElementById("btnRefreshLeaderboard");
    const leaderboardRefreshStatus = document.getElementById("leaderboardRefreshStatus");
    const liveLeaderboardBody = document.getElementById("liveLeaderboardBody");
    let currentPerkChoices = [];

    // 魚種規格（與後端 GameRules 嚴格一致）
    const FISH_SPECS = {
        red: {
            type: "red",
            name: "小紅魚",
            points: 10,
            durabilityCost: 4,
            radius: 14,
            minSpeed: 95,
            maxSpeed: 155,
            bodyColor: "#ff5a36",
            finColor: "#ff9b71",
            accentColor: "#ffe0d1"
        },
        ranchu: {
            type: "ranchu",
            name: "蘭壽",
            points: 30,
            durabilityCost: 10,
            radius: 21,
            minSpeed: 65,
            maxSpeed: 110,
            bodyColor: "#ff8c1a",
            finColor: "#ffd28a",
            accentColor: "#ffffff"
        },
        koi: {
            type: "koi",
            name: "高分錦鯉",
            points: 80,
            durabilityCost: 18,
            radius: 28,
            minSpeed: 55,
            maxSpeed: 95,
            bodyColor: "#fff8eb",
            finColor: "#f7c948",
            accentColor: "#e63946"
        }
    };

    // 五種肉鴿天賦卡定義
    const PERK_POOL = [
        {
            id: "waterproof",
            name: "防水塗層",
            icon: "🛡️",
            rarity: "normal",
            badge: "防禦回復",
            desc: "立即回復 +35 紙網耐久度，並在接下來 8 秒內完全免疫快速移動造成的水壓耗損。"
        },
        {
            id: "magnet",
            name: "夜市磁鐵",
            icon: "🧲",
            rarity: "normal",
            badge: "聚魚吸力",
            desc: "接下來 12 秒內，紙網周圍產生磁場，自動將附近的小紅魚與蘭壽吸向網框。"
        },
        {
            id: "koi_frenzy",
            name: "錦鯉狂潮",
            icon: "🎏",
            rarity: "golden",
            badge: "金色天賦",
            desc: "接下來 15 秒內高分錦鯉出現機率翻倍，且池中立刻額外游入 4 尾高分錦鯉！"
        },
        {
            id: "time_freeze",
            name: "時間凍結",
            icon: "❄️",
            rarity: "normal",
            badge: "全場緩速",
            desc: "接下來 10 秒內全場魚群游速降低 50%，讓高分大魚無處可逃。"
        },
        {
            id: "all_in",
            name: "孤注一擲",
            icon: "🔥",
            rarity: "golden",
            badge: "金色高風險",
            desc: "本局剩餘時間內所有撈魚得分永久 ×2！代價：當前紙網耐久度立刻減半。"
        }
    ];

    // 遊戲執行狀態
    const state = {
        running: false,
        paused: false,
        submitting: false,
        sessionId: null,
        durationSeconds: 60,
        perkIntervalSeconds: 15,
        elapsedSeconds: 0,
        perkTriggersDone: 0,
        attemptsUsed: 0,
        maxAttempts: 3,

        // 局外強化數值（由後端 StartSession 注入）
        maxDurability: Number(root.dataset.maxDurability) || 100,
        durability: Number(root.dataset.maxDurability) || 100,
        scoopRadius: Number(root.dataset.scoopRadius) || 34,
        luckBonusPercent: Number(root.dataset.luckBonus) || 0,

        // 得分與明細
        score: 0,
        scoreMultiplier: 1,
        caughtFish: { red: 0, ranchu: 0, koi: 0 },
        selectedPerks: [],

        // 即時 Buff 剩餘秒數
        buffs: {
            waterproof: 0,
            magnet: 0,
            koiFrenzy: 0,
            timeFreeze: 0
        },

        // 紙網（滑鼠）狀態
        poi: {
            x: WIDTH / 2,
            y: HEIGHT / 2,
            prevX: WIDTH / 2,
            prevY: HEIGHT / 2,
            speed: 0,
            scoopAnim: 0,
            scoopCooldown: 0,
            waterStress: 0
        },

        fishes: [],
        ripples: [],
        popups: [],
        caustics: [],
        lastFrameTime: 0,
        accumulatedActiveMs: 0,
        segmentStartPerf: null,
        lastClockPerf: 0,
        watchdogId: null
    };

    // 初始化水波紋背景光點
    for (let i = 0; i < 18; i++) {
        state.caustics.push({
            x: Math.random() * WIDTH,
            y: Math.random() * HEIGHT,
            r: 24 + Math.random() * 48,
            vx: (Math.random() - 0.5) * 18,
            vy: (Math.random() - 0.5) * 14,
            phase: Math.random() * Math.PI * 2
        });
    }

    function randomRange(min, max) {
        return min + Math.random() * (max - min);
    }

    function pickFishType() {
        const luckRatio = state.luckBonusPercent / 100;
        let koiWeight = 0.11 * (1 + luckRatio);
        if (state.buffs.koiFrenzy > 0) {
            koiWeight *= 2.1;
        }
        const ranchuWeight = 0.28 + luckRatio * 0.06;
        const roll = Math.random();
        if (roll < koiWeight) return "koi";
        if (roll < koiWeight + ranchuWeight) return "ranchu";
        return "red";
    }

    function spawnFish(forceType = null, fromEdge = true) {
        const type = forceType || pickFishType();
        const spec = FISH_SPECS[type];
        const speed = randomRange(spec.minSpeed, spec.maxSpeed);

        let x, y, angle;
        if (fromEdge) {
            const side = Math.floor(Math.random() * 4);
            if (side === 0) {
                x = -spec.radius * 2;
                y = randomRange(50, HEIGHT - 50);
                angle = randomRange(-0.55, 0.55);
            } else if (side === 1) {
                x = WIDTH + spec.radius * 2;
                y = randomRange(50, HEIGHT - 50);
                angle = Math.PI + randomRange(-0.55, 0.55);
            } else if (side === 2) {
                x = randomRange(50, WIDTH - 50);
                y = -spec.radius * 2;
                angle = Math.PI / 2 + randomRange(-0.6, 0.6);
            } else {
                x = randomRange(50, WIDTH - 50);
                y = HEIGHT + spec.radius * 2;
                angle = -Math.PI / 2 + randomRange(-0.6, 0.6);
            }
        } else {
            x = randomRange(60, WIDTH - 60);
            y = randomRange(60, HEIGHT - 60);
            angle = Math.random() * Math.PI * 2;
        }

        state.fishes.push({
            type,
            spec,
            x,
            y,
            vx: Math.cos(angle) * speed,
            vy: Math.sin(angle) * speed,
            baseSpeed: speed,
            angle,
            tailPhase: Math.random() * Math.PI * 2,
            turnTimer: randomRange(1.2, 3.2),
            caughtAnim: 0
        });
    }

    function seedInitialPond() {
        state.fishes = [];
        for (let i = 0; i < 18; i++) {
            spawnFish(null, false);
        }
    }

    function addRipple(x, y, maxRadius, color = "rgba(255,255,255,0.45)") {
        state.ripples.push({ x, y, r: 8, maxRadius, alpha: 0.75, color });
    }

    function addPopup(x, y, text, color = "#fff3b0") {
        state.popups.push({ x, y, text, color, life: 1.0 });
    }

    function updateHud() {
        const remaining = Math.max(0, state.durationSeconds - state.elapsedSeconds);
        hudTimer.textContent = `${remaining.toFixed(1)}s`;
        hudScore.textContent = String(state.score);
        hudMultiplierBadge.classList.toggle("d-none", state.scoreMultiplier <= 1);

        const curDur = Math.max(0, Math.ceil(state.durability));
        const maxDur = Math.max(1, state.maxDurability);
        const pct = Math.max(0, Math.min(100, (state.durability / maxDur) * 100));
        hudDurabilityText.textContent = `${curDur} / ${maxDur}`;
        hudDurabilityBar.style.width = `${pct}%`;
        hudDurabilityBar.classList.remove("bg-success", "bg-warning", "bg-danger");
        if (pct > 55) hudDurabilityBar.classList.add("bg-success");
        else if (pct > 25) hudDurabilityBar.classList.add("bg-warning");
        else hudDurabilityBar.classList.add("bg-danger");

        hudRedCount.textContent = String(state.caughtFish.red);
        hudRanchuCount.textContent = String(state.caughtFish.ranchu);
        hudKoiCount.textContent = String(state.caughtFish.koi);

        const badges = [];
        if (state.buffs.waterproof > 0) {
            badges.push(`<span class="badge bg-info text-dark">🛡️ 防水 ${state.buffs.waterproof.toFixed(0)}s</span>`);
        }
        if (state.buffs.magnet > 0) {
            badges.push(`<span class="badge bg-primary">🧲 磁鐵 ${state.buffs.magnet.toFixed(0)}s</span>`);
        }
        if (state.buffs.koiFrenzy > 0) {
            badges.push(`<span class="badge bg-warning text-dark">🎏 錦鯉狂潮 ${state.buffs.koiFrenzy.toFixed(0)}s</span>`);
        }
        if (state.buffs.timeFreeze > 0) {
            badges.push(`<span class="badge bg-secondary">❄️ 凍結 ${state.buffs.timeFreeze.toFixed(0)}s</span>`);
        }
        if (state.scoreMultiplier > 1) {
            badges.push(`<span class="badge bg-danger">🔥 孤注一擲 ×2</span>`);
        }
        if (state.poi.waterStress > 0.2 && state.buffs.waterproof <= 0) {
            badges.push(`<span class="badge bg-danger">⚠️ 移動過快・水壓扣耐久</span>`);
        }
        hudActiveBuffs.innerHTML = badges.join("");
    }

    // 滑鼠與觸控座標轉換
    function updatePointerPosition(clientX, clientY) {
        const rect = canvas.getBoundingClientRect();
        const scaleX = WIDTH / rect.width;
        const scaleY = HEIGHT / rect.height;
        state.poi.x = Math.max(20, Math.min(WIDTH - 20, (clientX - rect.left) * scaleX));
        state.poi.y = Math.max(20, Math.min(HEIGHT - 20, (clientY - rect.top) * scaleY));
    }

    canvas.addEventListener("pointermove", (e) => {
        updatePointerPosition(e.clientX, e.clientY);
    });

    canvas.addEventListener("pointerdown", (e) => {
        updatePointerPosition(e.clientX, e.clientY);
        if (!state.running || state.paused || state.submitting) return;
        attemptScoop();
    });

    function attemptScoop() {
        if (state.poi.scoopCooldown > 0) return;

        state.poi.scoopCooldown = 0.22;
        state.poi.scoopAnim = 1.0;
        addRipple(state.poi.x, state.poi.y, state.scoopRadius + 24, "rgba(255, 240, 200, 0.7)");

        // 找出網框範圍內的金魚，依距離由近到遠排序
        const candidates = [];
        for (let i = 0; i < state.fishes.length; i++) {
            const f = state.fishes[i];
            const dist = Math.hypot(f.x - state.poi.x, f.y - state.poi.y);
            if (dist <= state.scoopRadius + f.spec.radius * 0.55) {
                candidates.push({ index: i, fish: f, dist });
            }
        }

        if (candidates.length === 0) {
            // 空撈略微消耗 1 點水阻耐久（防水塗層保護時免扣）
            if (state.buffs.waterproof <= 0) {
                state.durability = Math.max(0, state.durability - 1);
            }
            return;
        }

        candidates.sort((a, b) => a.dist - b.dist);

        // 單次撈取最多撈起 2 條小魚，或 1 條大魚（錦鯉／蘭壽）
        const caughtIndices = [];
        let weightCount = 0;
        for (const item of candidates) {
            const slotWeight = item.fish.type === "red" ? 1 : 2;
            if (weightCount + slotWeight > 2 && caughtIndices.length > 0) break;
            caughtIndices.push(item.index);
            weightCount += slotWeight;
            if (weightCount >= 2) break;
        }

        // 由大索引往小索引移除避免位移錯亂
        caughtIndices.sort((a, b) => b - a);
        for (const idx of caughtIndices) {
            const fish = state.fishes[idx];
            state.fishes.splice(idx, 1);

            const gained = fish.spec.points * state.scoreMultiplier;
            state.score += gained;
            state.caughtFish[fish.type] += 1;

            // 魚體越重扣越多耐久（防水塗層減免 30% 魚重耗損）
            const dmgFactor = state.buffs.waterproof > 0 ? 0.7 : 1.0;
            state.durability = Math.max(0, state.durability - fish.spec.durabilityCost * dmgFactor);

            const color = fish.type === "koi" ? "#ffd166" : fish.type === "ranchu" ? "#ffb703" : "#ffffff";
            const suffix = state.scoreMultiplier > 1 ? " (×2!)" : "";
            addPopup(fish.x, fish.y - 10, `+${gained}${suffix}`, color);
            addRipple(fish.x, fish.y, 46, "rgba(255, 209, 102, 0.8)");
        }

        // 維持池中魚群數量
        while (state.fishes.length < 18) {
            spawnFish(null, true);
        }

        updateHud();
        if (state.durability <= 0) {
            finishGame("paper_torn");
        }
    }

    // 肉鴿三選一抽卡（好運招財貓提高金色天賦權重）
    function drawThreePerks() {
        const available = PERK_POOL.filter((p) => {
            if (p.id === "all_in" && state.selectedPerks.includes("all_in")) return false;
            return true;
        });

        const luckBoost = 1 + (state.luckBonusPercent / 100) * 1.4;
        const pool = available.map((p) => ({
            perk: p,
            weight: p.rarity === "golden" ? 1.0 * luckBoost : 1.0
        }));

        const picked = [];
        while (picked.length < 3 && pool.length > 0) {
            const totalW = pool.reduce((sum, item) => sum + item.weight, 0);
            let r = Math.random() * totalW;
            let chosenIdx = 0;
            for (let i = 0; i < pool.length; i++) {
                r -= pool[i].weight;
                if (r <= 0) {
                    chosenIdx = i;
                    break;
                }
            }
            picked.push(pool[chosenIdx].perk);
            pool.splice(chosenIdx, 1);
        }
        return picked;
    }

    function freezeActiveClock(nowPerf = performance.now()) {
        if (state.segmentStartPerf !== null) {
            state.accumulatedActiveMs += Math.max(0, nowPerf - state.segmentStartPerf);
            state.segmentStartPerf = null;
        }
        state.elapsedSeconds = Math.min(state.durationSeconds, state.accumulatedActiveMs / 1000);
    }

    function resumeActiveClock(nowPerf = performance.now()) {
        state.segmentStartPerf = nowPerf;
        state.lastClockPerf = nowPerf;
        state.lastFrameTime = nowPerf;
    }

    function stopWatchdog() {
        if (state.watchdogId !== null) {
            clearInterval(state.watchdogId);
            state.watchdogId = null;
        }
    }

    // 依真實經過時間推進比賽倒數與 Buff（不受低幀率或分頁降頻影響）
    function syncActiveClock(nowPerf) {
        if (!state.running || state.paused || state.submitting || state.segmentStartPerf === null) {
            return -1;
        }

        const clockDt = Math.max(0, (nowPerf - state.lastClockPerf) / 1000);
        state.lastClockPerf = Math.max(state.lastClockPerf, nowPerf);

        const totalMs = state.accumulatedActiveMs + Math.max(0, nowPerf - state.segmentStartPerf);
        state.elapsedSeconds = Math.min(state.durationSeconds, totalMs / 1000);

        state.buffs.waterproof = Math.max(0, state.buffs.waterproof - clockDt);
        state.buffs.magnet = Math.max(0, state.buffs.magnet - clockDt);
        state.buffs.koiFrenzy = Math.max(0, state.buffs.koiFrenzy - clockDt);
        state.buffs.timeFreeze = Math.max(0, state.buffs.timeFreeze - clockDt);

        if (state.elapsedSeconds >= state.durationSeconds) {
            state.elapsedSeconds = state.durationSeconds;
            updateHud();
            finishGame("time_up");
            return -1;
        }

        const nextPerkThreshold = (state.perkTriggersDone + 1) * state.perkIntervalSeconds;
        if (
            state.perkTriggersDone < 3 &&
            state.elapsedSeconds >= nextPerkThreshold &&
            state.elapsedSeconds < state.durationSeconds - 2
        ) {
            freezeActiveClock(nowPerf);
            updateHud();
            openPerkModal();
            return -1;
        }

        return clockDt;
    }

    function openPerkModal() {
        freezeActiveClock(performance.now());
        state.paused = true;
        state.perkTriggersDone += 1;
        perkRoundLabel.textContent = `第 ${state.perkTriggersDone} / 3 次天賦抉擇`;

        const choices = drawThreePerks();
        currentPerkChoices = choices;
        perkChoicesContainer.innerHTML = "";

        choices.forEach((perk, idx) => {
            const col = document.createElement("div");
            col.className = "col-md-4";
            const isGolden = perk.rarity === "golden";
            col.innerHTML = `
                <button type="button" class="perk-choice-card ${isGolden ? "perk-golden" : ""} w-100 h-100 text-start p-3 rounded-4 border-0" data-perk-index="${idx}">
                    <div class="d-flex justify-content-between align-items-center mb-2">
                        <span class="fs-2" aria-hidden="true">${perk.icon}</span>
                        <div class="d-flex align-items-center gap-1">
                            <span class="badge bg-light text-dark nk-tabular">${idx + 1}</span>
                            <span class="badge ${isGolden ? "bg-warning text-dark" : "bg-info text-dark"}">${perk.badge}</span>
                        </div>
                    </div>
                    <div class="fw-bold fs-5 mb-2">${perk.name}</div>
                    <div class="small opacity-90">${perk.desc}</div>
                </button>
            `;
            col.querySelector("button").addEventListener("click", () => applyPerk(perk));
            perkChoicesContainer.appendChild(col);
        });

        perkOverlay.classList.remove("d-none");
        perkOverlay.classList.add("d-flex");
        const firstBtn = perkChoicesContainer.querySelector("button");
        if (firstBtn) firstBtn.focus();
    }

    function applyPerk(perk) {
        state.selectedPerks.push(perk.id);

        switch (perk.id) {
            case "waterproof":
                state.durability = Math.min(state.maxDurability, state.durability + 35);
                state.buffs.waterproof = 8;
                addPopup(WIDTH / 2, HEIGHT / 2, "🛡️ 防水塗層啟動！耐久 +35", "#90e0ef");
                break;
            case "magnet":
                state.buffs.magnet = 12;
                addPopup(WIDTH / 2, HEIGHT / 2, "🧲 夜市磁鐵啟動！", "#a8dadc");
                break;
            case "koi_frenzy":
                state.buffs.koiFrenzy = 15;
                for (let i = 0; i < 4; i++) {
                    spawnFish("koi", true);
                }
                addPopup(WIDTH / 2, HEIGHT / 2, "🎏 錦鯉狂潮來襲！", "#ffd166");
                break;
            case "time_freeze":
                state.buffs.timeFreeze = 10;
                addPopup(WIDTH / 2, HEIGHT / 2, "❄️ 時間凍結！魚群減速 50%", "#caf0f8");
                break;
            case "all_in":
                state.scoreMultiplier = 2;
                state.durability = Math.max(5, Math.floor(state.durability / 2));
                addPopup(WIDTH / 2, HEIGHT / 2, "🔥 孤注一擲！得分 ×2！", "#ff6b6b");
                break;
        }

        perkOverlay.classList.add("d-none");
        perkOverlay.classList.remove("d-flex");
        currentPerkChoices = [];
        state.paused = false;
        resumeActiveClock(performance.now());
        updateHud();
    }

    // 遊戲主迴圈更新（simDt 限幅 0.05s 保物理穩定；clockDt 採真實經過時間）
    function update(simDt, clockDt) {
        // 1. 計算滑鼠移動水壓與紙網耗損（使用真實經過秒數避免低幀率誤判暴速）
        const dx = state.poi.x - state.poi.prevX;
        const dy = state.poi.y - state.poi.prevY;
        const velocityDt = Math.max(0.016, clockDt);
        const speed = Math.hypot(dx, dy) / velocityDt;
        state.poi.speed = speed;
        state.poi.prevX = state.poi.x;
        state.poi.prevY = state.poi.y;
        state.poi.scoopCooldown = Math.max(0, state.poi.scoopCooldown - clockDt);
        state.poi.scoopAnim = Math.max(0, state.poi.scoopAnim - simDt * 4.5);

        const safeSpeed = 280;
        if (speed > safeSpeed && state.buffs.waterproof <= 0) {
            const excess = (speed - safeSpeed) / 140;
            state.poi.waterStress = Math.min(1, excess * 0.45);
            state.durability = Math.max(0, state.durability - excess * 8.5 * Math.min(0.25, clockDt));
            if (Math.random() < 0.25) {
                addRipple(state.poi.x, state.poi.y, 26, "rgba(255, 130, 130, 0.55)");
            }
            if (state.durability <= 0) {
                updateHud();
                finishGame("paper_torn");
                return;
            }
        } else {
            state.poi.waterStress = Math.max(0, state.poi.waterStress - simDt * 3);
        }

        // 2. 更新魚群移動與夜市磁鐵吸力
        const speedScale = state.buffs.timeFreeze > 0 ? 0.5 : 1.0;
        for (let i = state.fishes.length - 1; i >= 0; i--) {
            const f = state.fishes[i];
            f.turnTimer -= simDt;
            if (f.turnTimer <= 0) {
                f.turnTimer = randomRange(1.2, 3.0);
                const turnDelta = randomRange(-0.9, 0.9);
                const curAngle = Math.atan2(f.vy, f.vx) + turnDelta;
                f.vx = Math.cos(curAngle) * f.baseSpeed;
                f.vy = Math.sin(curAngle) * f.baseSpeed;
            }

            // 夜市磁鐵效果：吸引範圍 210px 內的小紅魚與蘭壽
            if (state.buffs.magnet > 0 && f.type !== "koi") {
                const toPoiX = state.poi.x - f.x;
                const toPoiY = state.poi.y - f.y;
                const dist = Math.hypot(toPoiX, toPoiY);
                if (dist > 6 && dist < 210) {
                    const pull = 220 * simDt;
                    f.x += (toPoiX / dist) * pull;
                    f.y += (toPoiY / dist) * pull;
                }
            }

            f.x += f.vx * speedScale * simDt;
            f.y += f.vy * speedScale * simDt;
            f.angle = Math.atan2(f.vy, f.vx);
            f.tailPhase += simDt * (8 + f.baseSpeed * 0.05) * speedScale;

            // 游出邊界一段距離後回收並補生成新魚
            const margin = 80;
            if (f.x < -margin || f.x > WIDTH + margin || f.y < -margin || f.y > HEIGHT + margin) {
                state.fishes.splice(i, 1);
            }
        }

        const targetFishCount = state.buffs.koiFrenzy > 0 ? 22 : 18;
        while (state.fishes.length < targetFishCount) {
            spawnFish(null, true);
        }

        // 3. 更新水面光斑、漣漪與得分浮字
        for (const c of state.caustics) {
            c.x = (c.x + c.vx * simDt + WIDTH) % WIDTH;
            c.y = (c.y + c.vy * simDt + HEIGHT) % HEIGHT;
            c.phase += simDt * 1.4;
        }
        for (let i = state.ripples.length - 1; i >= 0; i--) {
            const r = state.ripples[i];
            r.r += 75 * simDt;
            r.alpha -= 1.2 * simDt;
            if (r.alpha <= 0 || r.r >= r.maxRadius) state.ripples.splice(i, 1);
        }
        for (let i = state.popups.length - 1; i >= 0; i--) {
            const p = state.popups[i];
            p.y -= 42 * simDt;
            p.life -= simDt * 1.1;
            if (p.life <= 0) state.popups.splice(i, 1);
        }

        updateHud();
    }

    // Canvas 繪製
    function drawBackground() {
        const grad = ctx.createRadialGradient(WIDTH / 2, HEIGHT / 2, 40, WIDTH / 2, HEIGHT / 2, WIDTH * 0.65);
        if (state.buffs.timeFreeze > 0) {
            grad.addColorStop(0, "#1d6fa5");
            grad.addColorStop(1, "#0d3154");
        } else {
            grad.addColorStop(0, "#126d9b");
            grad.addColorStop(1, "#08334f");
        }
        ctx.fillStyle = grad;
        ctx.fillRect(0, 0, WIDTH, HEIGHT);

        // 水底微光光斑
        for (const c of state.caustics) {
            const alpha = 0.04 + Math.sin(c.phase) * 0.025;
            ctx.beginPath();
            ctx.arc(c.x, c.y, c.r, 0, Math.PI * 2);
            ctx.fillStyle = `rgba(173, 232, 244, ${alpha})`;
            ctx.fill();
        }

        // 祭典木池邊框
        ctx.strokeStyle = "#8d5524";
        ctx.lineWidth = 10;
        ctx.strokeRect(5, 5, WIDTH - 10, HEIGHT - 10);
    }

    function drawFish(f) {
        const { spec } = f;
        const r = spec.radius;
        const wag = Math.sin(f.tailPhase) * 0.35;

        ctx.save();
        ctx.translate(f.x, f.y);
        ctx.rotate(f.angle);

        // 錦鯉金色微光
        if (f.type === "koi") {
            ctx.beginPath();
            ctx.arc(0, 0, r * 1.3, 0, Math.PI * 2);
            ctx.fillStyle = "rgba(255, 215, 102, 0.16)";
            ctx.fill();
        }

        // 水底陰影
        ctx.beginPath();
        ctx.ellipse(-2, 6, r * 0.95, r * 0.5, 0, 0, Math.PI * 2);
        ctx.fillStyle = "rgba(0, 18, 36, 0.28)";
        ctx.fill();

        // 搖曳尾鰭
        ctx.save();
        ctx.translate(-r * 0.85, 0);
        ctx.rotate(wag);
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.lineTo(-r * 0.95, -r * 0.58);
        ctx.quadraticCurveTo(-r * 0.65, 0, -r * 0.95, r * 0.58);
        ctx.closePath();
        ctx.fillStyle = spec.finColor;
        ctx.fill();
        ctx.restore();

        // 左右胸鰭
        ctx.fillStyle = spec.finColor;
        ctx.beginPath();
        ctx.ellipse(r * 0.1, -r * 0.55, r * 0.35, r * 0.18, -0.5, 0, Math.PI * 2);
        ctx.ellipse(r * 0.1, r * 0.55, r * 0.35, r * 0.18, 0.5, 0, Math.PI * 2);
        ctx.fill();

        // 魚身
        ctx.beginPath();
        ctx.ellipse(0, 0, r, f.type === "ranchu" ? r * 0.68 : r * 0.52, 0, 0, Math.PI * 2);
        ctx.fillStyle = spec.bodyColor;
        ctx.fill();

        // 花紋
        if (f.type === "koi") {
            ctx.fillStyle = spec.accentColor;
            ctx.beginPath();
            ctx.arc(r * 0.32, -r * 0.1, r * 0.24, 0, Math.PI * 2);
            ctx.arc(-r * 0.25, r * 0.12, r * 0.22, 0, Math.PI * 2);
            ctx.fill();
            ctx.fillStyle = "#f7c948";
            ctx.beginPath();
            ctx.arc(0, -r * 0.14, r * 0.18, 0, Math.PI * 2);
            ctx.fill();
        } else if (f.type === "ranchu") {
            ctx.fillStyle = spec.accentColor;
            ctx.beginPath();
            ctx.arc(-r * 0.1, 0, r * 0.3, 0, Math.PI * 2);
            ctx.fill();
        } else {
            ctx.fillStyle = spec.accentColor;
            ctx.beginPath();
            ctx.ellipse(r * 0.15, 0, r * 0.35, r * 0.18, 0, 0, Math.PI * 2);
            ctx.fill();
        }

        // 眼睛
        ctx.fillStyle = "#111";
        ctx.beginPath();
        ctx.arc(r * 0.58, -r * 0.2, Math.max(1.8, r * 0.1), 0, Math.PI * 2);
        ctx.arc(r * 0.58, r * 0.2, Math.max(1.8, r * 0.1), 0, Math.PI * 2);
        ctx.fill();

        ctx.restore();
    }

    function drawPoi() {
        const { x, y, scoopAnim, waterStress } = state.poi;
        const r = state.scoopRadius * (1 - scoopAnim * 0.12);
        const durRatio = Math.max(0, state.durability / Math.max(1, state.maxDurability));

        ctx.save();
        ctx.translate(x, y);

        // 夜市磁鐵範圍圈
        if (state.buffs.magnet > 0) {
            ctx.beginPath();
            ctx.arc(0, 0, 165, 0, Math.PI * 2);
            ctx.strokeStyle = "rgba(144, 224, 239, 0.35)";
            ctx.setLineDash([8, 6]);
            ctx.lineWidth = 2;
            ctx.stroke();
            ctx.setLineDash([]);
        }

        // 紙網握柄
        ctx.save();
        ctx.rotate(Math.PI / 4);
        ctx.fillStyle = "#ff4d6d";
        ctx.fillRect(r - 2, -5, 42, 10);
        ctx.restore();

        // 宣紙半透明網面
        ctx.beginPath();
        ctx.arc(0, 0, r, 0, Math.PI * 2);
        if (state.buffs.waterproof > 0) {
            ctx.fillStyle = "rgba(144, 224, 239, 0.42)";
        } else if (waterStress > 0.2) {
            ctx.fillStyle = "rgba(255, 160, 160, 0.42)";
        } else {
            ctx.fillStyle = `rgba(255, 255, 255, ${0.22 + durRatio * 0.26})`;
        }
        ctx.fill();

        // 耐久偏低時繪製紙面裂痕
        if (durRatio < 0.6) {
            ctx.strokeStyle = "rgba(10, 45, 70, 0.55)";
            ctx.lineWidth = 1.5;
            ctx.beginPath();
            ctx.moveTo(-r * 0.3, -r * 0.2);
            ctx.lineTo(0, r * 0.05);
            ctx.lineTo(r * 0.25, -r * 0.15);
            if (durRatio < 0.3) {
                ctx.moveTo(0, r * 0.05);
                ctx.lineTo(-r * 0.15, r * 0.45);
                ctx.moveTo(-r * 0.4, r * 0.1);
                ctx.lineTo(r * 0.35, r * 0.25);
            }
            ctx.stroke();
        }

        // 外圍網框
        ctx.beginPath();
        ctx.arc(0, 0, r, 0, Math.PI * 2);
        ctx.lineWidth = 4;
        ctx.strokeStyle = state.scoreMultiplier > 1
            ? "#ffd166"
            : state.buffs.waterproof > 0
                ? "#48cae4"
                : "#ff4d6d";
        ctx.stroke();

        ctx.restore();
    }

    function render() {
        drawBackground();

        // 繪製水波紋
        for (const r of state.ripples) {
            ctx.beginPath();
            ctx.arc(r.x, r.y, r.r, 0, Math.PI * 2);
            ctx.strokeStyle = r.color;
            ctx.globalAlpha = Math.max(0, r.alpha);
            ctx.lineWidth = 2;
            ctx.stroke();
            ctx.globalAlpha = 1;
        }

        for (const f of state.fishes) {
            drawFish(f);
        }

        if (state.running) {
            drawPoi();
        }

        // 得分與天賦浮字
        for (const p of state.popups) {
            ctx.save();
            ctx.globalAlpha = Math.max(0, p.life);
            ctx.font = "bold 20px system-ui, -apple-system, sans-serif";
            ctx.textAlign = "center";
            ctx.fillStyle = "rgba(0, 0, 0, 0.55)";
            ctx.fillText(p.text, p.x + 1.5, p.y + 1.5);
            ctx.fillStyle = p.color;
            ctx.fillText(p.text, p.x, p.y);
            ctx.restore();
        }
    }

    function gameLoop(now) {
        if (!state.running) return;
        const simDt = Math.min(0.05, Math.max(0, (now - state.lastFrameTime) / 1000));
        state.lastFrameTime = now;

        if (!state.paused) {
            const clockDt = syncActiveClock(now);
            if (clockDt >= 0) {
                update(simDt, clockDt);
            }
        }
        render();
        if (state.running) {
            requestAnimationFrame(gameLoop);
        }
    }

    // 呼叫後端 StartSession 開局
    async function startNewRound() {
        if (btnStartGame) btnStartGame.disabled = true;
        if (btnPlayAgain) btnPlayAgain.disabled = true;
        if (startStatusHint) startStatusHint.textContent = "正在向伺服器驗證資格並核發防作弊 SessionId...";

        try {
            const resp = await fetch(startUrl, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": antiForgeryToken
                },
                body: JSON.stringify({ slotId })
            });
            const data = await resp.json();
            if (!resp.ok || !data.success) {
                const msg = data.message || "無法開始遊戲，請確認參賽資格或剩餘局數。";
                if (startStatusHint) {
                    startStatusHint.className = "small text-danger fw-semibold mt-2";
                    startStatusHint.textContent = msg;
                }
                if (resultOverlay.classList.contains("d-flex")) {
                    resultBadge.className = "badge bg-warning text-dark mb-2 px-3 py-2";
                    resultBadge.textContent = "無法開啟新局";
                    resultMessage.textContent = msg;
                }
                if (btnStartGame) btnStartGame.disabled = false;
                if (btnPlayAgain) btnPlayAgain.disabled = false;
                return;
            }
            if (startStatusHint) {
                startStatusHint.className = "small text-muted mt-2";
            }

            // 注入後端回傳的 SessionId 與當下局外強化數值
            state.sessionId = data.sessionId;
            state.durationSeconds = data.durationSeconds || 60;
            state.perkIntervalSeconds = data.perkIntervalSeconds || 15;
            state.attemptsUsed = data.attemptsUsed;
            state.maxAttempts = data.maxAttempts;

            if (data.stats) {
                state.maxDurability = data.stats.maxDurability;
                state.scoopRadius = data.stats.scoopRadius;
                state.luckBonusPercent = data.stats.luckBonusPercent;
            }

            state.durability = state.maxDurability;
            state.elapsedSeconds = 0;
            state.accumulatedActiveMs = 0;
            state.perkTriggersDone = 0;
            state.score = 0;
            state.scoreMultiplier = 1;
            state.caughtFish = { red: 0, ranchu: 0, koi: 0 };
            state.selectedPerks = [];
            state.buffs = { waterproof: 0, magnet: 0, koiFrenzy: 0, timeFreeze: 0 };
            state.ripples = [];
            state.popups = [];
            state.running = true;
            state.paused = false;
            state.submitting = false;

            hudAttempts.textContent = `${state.attemptsUsed} / ${state.maxAttempts}`;
            startOverlay.classList.add("d-none");
            startOverlay.classList.remove("d-flex");
            resultOverlay.classList.add("d-none");
            resultOverlay.classList.remove("d-flex");

            seedInitialPond();
            updateHud();
            const startNow = performance.now();
            resumeActiveClock(startNow);
            stopWatchdog();
            state.watchdogId = setInterval(() => {
                if (!state.running || state.paused || state.submitting) return;
                const clockDt = syncActiveClock(performance.now());
                if (clockDt >= 0) {
                    updateHud();
                }
            }, 250);
            requestAnimationFrame(gameLoop);
        } catch (err) {
            console.error(err);
            const errMsg = "開局連線發生錯誤，請檢查網路狀態後再試一次。";
            if (startStatusHint) {
                startStatusHint.className = "small text-danger fw-semibold mt-2";
                startStatusHint.textContent = errMsg;
            }
            if (resultOverlay.classList.contains("d-flex")) {
                resultBadge.className = "badge bg-danger mb-2 px-3 py-2";
                resultBadge.textContent = "開局連線失敗";
                resultMessage.textContent = errMsg;
            }
            if (btnStartGame) btnStartGame.disabled = false;
            if (btnPlayAgain) btnPlayAgain.disabled = false;
        }
    }

    // 結算送出至後端防作弊驗算
    async function finishGame(endReason) {
        if (state.submitting) return;
        stopWatchdog();
        freezeActiveClock(performance.now());
        state.running = false;
        state.paused = false;
        state.submitting = true;
        render();

        resultTitle.textContent = endReason === "paper_torn" ? "紙網破掉了！本局提前結束" : "時間到！本局結算";
        resultBadge.className = "badge bg-secondary mb-2 px-3 py-2";
        resultBadge.textContent = "正在送交後端進行防作弊分數驗算...";
        resultMessage.textContent = "";
        resultScore.textContent = `${state.score} 分`;
        resultBreakdown.textContent = `小紅魚 ${state.caughtFish.red} 尾 ・ 蘭壽 ${state.caughtFish.ranchu} 尾 ・ 高分錦鯉 ${state.caughtFish.koi} 尾`;

        const perkNames = state.selectedPerks
            .map((id) => PERK_POOL.find((p) => p.id === id)?.name || id);
        resultPerks.textContent = perkNames.length > 0
            ? `本局選取天賦：${perkNames.join("、")}`
            : "本局未觸發天賦";

        btnPlayAgain.disabled = true;
        resultOverlay.classList.remove("d-none");
        resultOverlay.classList.add("d-flex");

        try {
            const payload = {
                sessionId: state.sessionId,
                reportedScore: state.score,
                playedSeconds: Number(state.elapsedSeconds.toFixed(2)),
                endReason,
                caughtFish: state.caughtFish,
                selectedPerks: state.selectedPerks
            };

            const resp = await fetch(submitUrl, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": antiForgeryToken
                },
                body: JSON.stringify(payload)
            });

            const data = await resp.json();
            if (resp.ok && data.success) {
                resultBadge.className = "badge bg-success mb-2 px-3 py-2";
                resultBadge.textContent = data.isNewRecord ? "後端驗算通過・刷新個人紀錄！" : "後端防作弊驗算通過";
                resultScore.textContent = `${data.verifiedScore} 分`;
                resultMessage.textContent = data.message;
                hudBestScore.textContent = String(data.bestScore);
                hudAttempts.textContent = `${data.attemptsUsed} / ${data.maxAttempts}`;
                renderLeaderboardRows(data.leaderboard, data.maxAttempts);

                const hasRemaining = data.attemptsUsed < data.maxAttempts;
                btnPlayAgain.classList.toggle("d-none", !hasRemaining);
                btnPlayAgain.disabled = !hasRemaining;
                if (hasRemaining) {
                    btnPlayAgain.focus();
                } else {
                    resultOverlay.querySelector("a")?.focus();
                }
            } else {
                resultBadge.className = "badge bg-danger mb-2 px-3 py-2";
                resultBadge.textContent = "防作弊驗證未通過";
                resultScore.textContent = "0 分";
                resultMessage.textContent = data.message || "分數封包異常，已遭系統拒絕。";
                if (data.leaderboard) {
                    renderLeaderboardRows(data.leaderboard, state.maxAttempts);
                }
                const hasRemaining = state.attemptsUsed < state.maxAttempts;
                btnPlayAgain.classList.toggle("d-none", !hasRemaining);
                btnPlayAgain.disabled = !hasRemaining;
            }
        } catch (err) {
            console.error(err);
            resultBadge.className = "badge bg-danger mb-2 px-3 py-2";
            resultBadge.textContent = "結算傳送失敗";
            resultMessage.textContent = "網路連線異常，未能送出本局成績。";
        }
    }

    function escapeHtml(text) {
        const div = document.createElement("div");
        div.textContent = text ?? "";
        return div.innerHTML;
    }

    function renderLeaderboardRows(entries, maxAttempts) {
        if (!liveLeaderboardBody) return;
        if (!entries || entries.length === 0) {
            liveLeaderboardBody.innerHTML = '<tr><td colspan="4" class="text-center text-muted py-4">目前尚無參賽者紀錄</td></tr>';
            return;
        }

        liveLeaderboardBody.innerHTML = entries
            .map((e) => {
                const medal = e.rank === 1 ? "🥇 1" : e.rank === 2 ? "🥈 2" : e.rank === 3 ? "🥉 3" : String(e.rank);
                const meBadge = e.isCurrentUser ? '<span class="badge bg-primary ms-1">我</span>' : "";
                return `
                    <tr class="${e.isCurrentUser ? "nk-row-me" : ""}">
                        <td class="ps-3 fw-bold nk-tabular">${medal}</td>
                        <td>
                            <div class="fw-semibold">${escapeHtml(e.displayName)}${meBadge}</div>
                            <div class="text-muted nk-tabular" style="font-size: 0.78rem;">${escapeHtml(e.studentId)}</div>
                        </td>
                        <td class="text-end fw-bold text-primary nk-tabular">${e.bestScore}</td>
                        <td class="text-end pe-3 text-muted nk-tabular">${e.attemptsUsed} / ${maxAttempts}</td>
                    </tr>
                `;
            })
            .join("");
    }

    async function refreshLeaderboard() {
        if (btnRefreshLeaderboard) {
            btnRefreshLeaderboard.disabled = true;
            btnRefreshLeaderboard.textContent = "重整中…";
        }
        if (leaderboardRefreshStatus) {
            leaderboardRefreshStatus.className = "small text-muted px-3 py-1 bg-light border-bottom";
            leaderboardRefreshStatus.textContent = "正在更新即時分數排行榜…";
        }
        try {
            const resp = await fetch(leaderboardUrl);
            if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
            const entries = await resp.json();
            renderLeaderboardRows(entries, state.maxAttempts);
            if (leaderboardRefreshStatus) {
                leaderboardRefreshStatus.className = "small text-success px-3 py-1 bg-light border-bottom";
                leaderboardRefreshStatus.textContent = `已更新（${new Date().toLocaleTimeString("zh-TW", { hour12: false })}）`;
            }
        } catch (err) {
            console.error(err);
            if (leaderboardRefreshStatus) {
                leaderboardRefreshStatus.className = "small text-danger px-3 py-1 bg-light border-bottom";
                leaderboardRefreshStatus.textContent = "排行榜重整失敗，請稍後再試。";
            }
        } finally {
            if (btnRefreshLeaderboard) {
                btnRefreshLeaderboard.disabled = false;
                btnRefreshLeaderboard.textContent = "重整";
            }
        }
    }

    // 鍵盤操作支援：天賦三選一開啟時可按 1 / 2 / 3 直接選取
    document.addEventListener("keydown", (e) => {
        if (!state.paused || currentPerkChoices.length === 0) return;
        if (e.key === "1" || e.key === "2" || e.key === "3") {
            const idx = Number(e.key) - 1;
            if (currentPerkChoices[idx]) {
                e.preventDefault();
                applyPerk(currentPerkChoices[idx]);
            }
        }
    });

    btnStartGame?.addEventListener("click", startNewRound);
    btnPlayAgain?.addEventListener("click", startNewRound);
    btnRefreshLeaderboard?.addEventListener("click", refreshLeaderboard);

    // 初始先繪製靜態水池背景與游動金魚作為預覽
    seedInitialPond();
    render();
})();
