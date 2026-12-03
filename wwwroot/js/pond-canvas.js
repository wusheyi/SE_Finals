(() => {
    "use strict";

    const canvas = document.getElementById("personalPondCanvas");
    const dataNode = document.getElementById("pondInitialData");
    if (!canvas || !dataNode) return;

    let initialData;
    try {
        initialData = JSON.parse(dataNode.textContent || "{}");
    } catch {
        return;
    }

    const ctx = canvas.getContext("2d");
    const WIDTH = canvas.width;
    const HEIGHT = canvas.height;
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    const equipped = new Set(initialData.equippedDecorations || []);
    const animationEvent = initialData.animationEvent || "";
    const heartbeatUrl = initialData.heartbeatUrl || "";
    const heartbeatIntervalSec = Math.max(30, Number(initialData.heartbeatIntervalSeconds) || 60);
    const dropFeedUrl = initialData.dropFeedUrl || "";
    const antiForgeryToken = document.querySelector('#pondHeartbeatForm input[name="__RequestVerificationToken"]')?.value ?? "";
    const pondOnlineStatus = document.getElementById("pondOnlineStatus");
    const pondDropHint = document.getElementById("pondDropHint");
    const modeButtons = Array.from(document.querySelectorAll("[data-pond-mode]"));

    const foodInventory = {
        0: Number(initialData.foodInventory?.[0] ?? initialData.foodInventory?.["0"] ?? 0),
        1: Number(initialData.foodInventory?.[1] ?? initialData.foodInventory?.["1"] ?? 0)
    };
    const pendingDrops = { 0: 0, 1: 0 };
    let activeMode = "ripple"; // "ripple" | "feed:0" | "feed:1"

    const SPECIES_PALETTE = {
        festival_red: {
            baseRadius: 15,
            minSpeed: 42,
            maxSpeed: 68,
            body: "#e64b35",
            fin: "#ff9b71",
            accent: "#ffe5d9",
            glow: null
        },
        chubby_ranchu: {
            baseRadius: 19,
            minSpeed: 32,
            maxSpeed: 54,
            body: "#f48c06",
            fin: "#ffd28a",
            accent: "#fff8f0",
            glow: null
        },
        clownfish: {
            baseRadius: 16,
            minSpeed: 44,
            maxSpeed: 70,
            body: "#ff6b1a",
            fin: "#ff9248",
            accent: "#ffffff",
            stripeEdge: "#141e2b",
            glow: null
        },
        blue_angelfish: {
            baseRadius: 20,
            minSpeed: 30,
            maxSpeed: 50,
            body: "#c8e7f5",
            fin: "#7ec8e3",
            accent: "#164e78",
            glow: "rgba(124, 231, 255, 0.14)"
        },
        neon_tetra: {
            baseRadius: 14,
            minSpeed: 54,
            maxSpeed: 82,
            body: "#dcebf7",
            fin: "#9bd7f0",
            accent: "#00e5ff",
            tailGlow: "#ff3b5c",
            glow: "rgba(0, 229, 255, 0.22)"
        },
        showa_koi: {
            baseRadius: 23,
            minSpeed: 30,
            maxSpeed: 50,
            body: "#fff8eb",
            fin: "#f4b63d",
            accent: "#c43b27",
            spot2: "#141e2b",
            glow: "rgba(255, 209, 102, 0.16)"
        },
        crystal_jellyfish: {
            baseRadius: 21,
            minSpeed: 20,
            maxSpeed: 34,
            body: "rgba(179, 236, 255, 0.78)",
            fin: "rgba(224, 247, 255, 0.65)",
            accent: "#e9a7ef",
            glow: "rgba(124, 231, 255, 0.28)"
        },
        betta_splendens: {
            baseRadius: 19,
            minSpeed: 30,
            maxSpeed: 48,
            body: "#d62839",
            fin: "#ff6b81",
            accent: "#fff1f2",
            spot2: "#2667ff",
            glow: "rgba(255, 107, 129, 0.22)"
        },
        golden_omamori_koi: {
            baseRadius: 25,
            minSpeed: 34,
            maxSpeed: 56,
            body: "#f4b63d",
            fin: "#ffd166",
            accent: "#fff4cc",
            spot2: "#d6492d",
            glow: "rgba(255, 209, 102, 0.34)"
        },
        starlight_manta: {
            baseRadius: 28,
            minSpeed: 26,
            maxSpeed: 44,
            body: "#1a3c6e",
            fin: "#2b6cb0",
            accent: "#7ce7ff",
            spot2: "#ffd166",
            glow: "rgba(124, 231, 255, 0.3)"
        }
    };

    function randomRange(min, max) {
        return min + Math.random() * (max - min);
    }

    const state = {
        time: 0,
        pointer: { x: -1, y: -1, active: false },
        hoveredFishId: null,
        fishes: [],
        ripples: [],
        pellets: [],
        popups: [],
        caustics: []
    };

    // 初始化水面光斑
    for (let i = 0; i < 14; i++) {
        state.caustics.push({
            x: Math.random() * WIDTH,
            y: Math.random() * HEIGHT,
            r: 22 + Math.random() * 44,
            vx: (Math.random() - 0.5) * 14,
            vy: (Math.random() - 0.5) * 10,
            phase: Math.random() * Math.PI * 2
        });
    }

    // 依後端資料建立悠游魚群
    for (const raw of initialData.fishes || []) {
        const pal = SPECIES_PALETTE[raw.speciesKey] || SPECIES_PALETTE.festival_red;
        const levelScale = 1 + (Math.max(1, raw.level) - 1) * 0.045;
        const speed = randomRange(pal.minSpeed, pal.maxSpeed);
        const angle = Math.random() * Math.PI * 2;
        state.fishes.push({
            id: raw.id,
            speciesKey: raw.speciesKey,
            speciesName: raw.speciesName,
            rarityName: raw.rarityName,
            nickname: raw.nickname,
            level: raw.level,
            hunger: raw.hunger,
            palette: pal,
            radius: pal.baseRadius * levelScale,
            x: randomRange(85, WIDTH - 85),
            y: randomRange(75, HEIGHT - 75),
            vx: Math.cos(angle) * speed,
            vy: Math.sin(angle) * speed,
            baseSpeed: speed,
            angle,
            tailPhase: Math.random() * Math.PI * 2,
            turnTimer: randomRange(1.4, 3.6)
        });
    }

    function addRipple(x, y, maxRadius, color = "rgba(255, 248, 238, 0.45)") {
        state.ripples.push({ x, y, r: 8, maxRadius, alpha: 0.72, color });
    }

    function addPopup(x, y, text, color = "#ffd166") {
        state.popups.push({ x, y, text, color, life: 1.35 });
    }

    function scatterPellets(count, centerX = WIDTH / 2, centerY = HEIGHT / 2) {
        for (let i = 0; i < count; i++) {
            const x = Math.max(90, Math.min(WIDTH - 90, centerX + randomRange(-170, 170)));
            const y = Math.max(70, Math.min(HEIGHT - 70, centerY + randomRange(-90, 90)));
            state.pellets.push({
                x,
                y,
                r: randomRange(4, 6),
                bobPhase: Math.random() * Math.PI * 2,
                foodType: 0,
                visualOnly: true
            });
            addRipple(x, y, 28, "rgba(255, 209, 102, 0.55)");
        }
    }

    function getSelectedFoodType() {
        if (!activeMode.startsWith("feed:")) return null;
        return Number(activeMode.split(":")[1]);
    }

    function getAvailableToDrop(foodType) {
        return Math.max(0, (foodInventory[foodType] || 0) - (pendingDrops[foodType] || 0));
    }

    function setDropHint(text, isError = false) {
        if (!pondDropHint) return;
        pondDropHint.textContent = text;
        pondDropHint.className = isError ? "text-danger fw-semibold" : "text-muted fw-semibold";
    }

    function refreshModeButtonsUi() {
        const hasFish = state.fishes.length > 0;
        const selectedType = getSelectedFoodType();
        if (selectedType !== null && (!hasFish || getAvailableToDrop(selectedType) <= 0)) {
            activeMode = "ripple";
        }

        canvas.classList.toggle("pond-feed-cursor", activeMode.startsWith("feed:"));

        for (const btn of modeButtons) {
            const mode = btn.dataset.pondMode;
            const isActive = mode === activeMode;

            if (mode === "ripple") {
                btn.classList.toggle("btn-primary", isActive);
                btn.classList.toggle("btn-outline-primary", !isActive);
            } else if (mode === "feed:0") {
                const avail = getAvailableToDrop(0);
                btn.disabled = !hasFish || avail <= 0;
                btn.classList.toggle("btn-primary", isActive);
                btn.classList.toggle("btn-outline-primary", !isActive);
            } else if (mode === "feed:1") {
                const avail = getAvailableToDrop(1);
                btn.disabled = !hasFish || avail <= 0;
                btn.classList.toggle("btn-warning", isActive);
                btn.classList.toggle("btn-outline-warning", !isActive);
            }
        }
    }

    function syncFoodInventoryDom(foodType, remainingQty, totalFoodCount) {
        foodInventory[foodType] = remainingQty;
        for (const el of document.querySelectorAll(`[data-food-qty="${foodType}"]`)) {
            el.textContent = String(remainingQty);
        }
        for (const btn of document.querySelectorAll(`[data-food-btn="${foodType}"]`)) {
            btn.disabled = remainingQty <= 0;
        }
        if (typeof totalFoodCount === "number") {
            for (const el of document.querySelectorAll("[data-total-food-count]")) {
                el.textContent = String(totalFoodCount);
            }
        }
        refreshModeButtonsUi();
    }

    function syncFishCardDom(fishVm) {
        if (!fishVm) return;
        const canvasFish = state.fishes.find((f) => f.id === fishVm.id);
        if (canvasFish) {
            canvasFish.hunger = fishVm.effectiveHunger;
            canvasFish.level = fishVm.level;
            const levelScale = 1 + (Math.max(1, fishVm.level) - 1) * 0.045;
            canvasFish.radius = canvasFish.palette.baseRadius * levelScale;
        }

        const levelEl = document.querySelector(`[data-fish-level="${fishVm.id}"]`);
        if (levelEl) levelEl.textContent = `Lv.${fishVm.level}`;

        const hungerTextEl = document.querySelector(`[data-fish-hunger-text="${fishVm.id}"]`);
        if (hungerTextEl) hungerTextEl.textContent = `${fishVm.effectiveHunger}%`;

        const hungerBarEl = document.querySelector(`[data-fish-hunger-bar="${fishVm.id}"]`);
        if (hungerBarEl) {
            hungerBarEl.style.width = `${fishVm.effectiveHunger}%`;
            hungerBarEl.setAttribute("aria-valuenow", String(fishVm.effectiveHunger));
            hungerBarEl.classList.remove("bg-success", "bg-warning", "bg-danger");
            if (fishVm.effectiveHunger >= 70) hungerBarEl.classList.add("bg-success");
            else if (fishVm.effectiveHunger >= 40) hungerBarEl.classList.add("bg-warning");
            else hungerBarEl.classList.add("bg-danger");
        }

        const expTextEl = document.querySelector(`[data-fish-exp-text="${fishVm.id}"]`);
        if (expTextEl) {
            expTextEl.textContent = fishVm.isMaxLevel
                ? "已滿級"
                : `${fishVm.experience} / ${fishVm.expToNextLevel}`;
        }

        const expBarEl = document.querySelector(`[data-fish-exp-bar="${fishVm.id}"]`);
        if (expBarEl) {
            expBarEl.style.width = `${fishVm.expPercent}%`;
            expBarEl.setAttribute("aria-valuenow", String(fishVm.expPercent));
        }
    }

    for (const btn of modeButtons) {
        btn.addEventListener("click", () => {
            const mode = btn.dataset.pondMode;
            if (!mode) return;
            activeMode = mode;
            refreshModeButtonsUi();

            if (activeMode === "ripple") {
                setDropHint("目前為賞魚模式：點擊水面可激起漣漪吸引魚群。");
            } else {
                const ft = getSelectedFoodType();
                const name = ft === 1 ? "特選錦鯉御膳" : "夜市基礎魚糧";
                setDropHint(`投餵模式（${name}）：點擊魚池任意位置即可投放 1 顆飼料，搶先游到的魚會吃下！`);
            }
        });
    }

    refreshModeButtonsUi();

    function dropSinglePellet(x, y, foodType) {
        if (state.fishes.length === 0) {
            setDropHint("魚池目前沒有魚，無法投放飼料。", true);
            return;
        }
        if (getAvailableToDrop(foodType) <= 0) {
            setDropHint("該款飼料庫存不足或皆已在池面待食，請先購買飼料。", true);
            refreshModeButtonsUi();
            return;
        }

        const clampedX = Math.max(30, Math.min(WIDTH - 30, x));
        const clampedY = Math.max(30, Math.min(HEIGHT - 30, y));
        pendingDrops[foodType] = (pendingDrops[foodType] || 0) + 1;

        state.pellets.push({
            x: clampedX,
            y: clampedY,
            r: foodType === 1 ? 6.8 : 5.4,
            bobPhase: Math.random() * Math.PI * 2,
            foodType,
            visualOnly: false
        });

        const rippleColor = foodType === 1 ? "rgba(255, 209, 102, 0.85)" : "rgba(255, 248, 238, 0.72)";
        addRipple(clampedX, clampedY, 54, rippleColor);

        // 讓附近魚群立刻感應到剛落下的這顆飼料
        for (const f of state.fishes) {
            const dx = clampedX - f.x;
            const dy = clampedY - f.y;
            const dist = Math.hypot(dx, dy);
            if (dist > 8) {
                const targetAngle = Math.atan2(dy, dx);
                f.vx = Math.cos(targetAngle) * (f.baseSpeed * 1.45);
                f.vy = Math.sin(targetAngle) * (f.baseSpeed * 1.45);
            }
        }

        const remainingAfterPending = getAvailableToDrop(foodType);
        const foodName = foodType === 1 ? "特選錦鯉御膳" : "夜市基礎魚糧";
        setDropHint(`已投放 1 顆${foodName}！等待魚群游過去吃下（還可再投 ${remainingAfterPending} 顆）。`);
        refreshModeButtonsUi();
    }

    async function consumeDroppedPellet(fish, pellet) {
        const foodType = pellet.foodType;
        pendingDrops[foodType] = Math.max(0, (pendingDrops[foodType] || 1) - 1);

        if (!dropFeedUrl || !antiForgeryToken) {
            refreshModeButtonsUi();
            return;
        }

        try {
            const resp = await fetch(dropFeedUrl, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": antiForgeryToken
                },
                body: JSON.stringify({
                    fishId: fish.id,
                    foodType
                })
            });

            const data = await resp.json();
            if (resp.ok && data.success) {
                syncFishCardDom(data.fish);
                syncFoodInventoryDom(foodType, data.remainingFoodQuantity, data.totalFoodCount);

                const popupText = data.levelsGained > 0
                    ? `✨ ${fish.nickname} 升等 Lv.${data.fish.level}！`
                    : `${fish.nickname} 飽食 +${data.hungerRestore}%`;
                addPopup(fish.x, fish.y - fish.radius - 10, popupText, data.levelsGained > 0 ? "#ffd166" : "#7ce7ff");
                setDropHint(data.message);
            } else {
                if (typeof data.remainingFoodQuantity === "number") {
                    syncFoodInventoryDom(foodType, data.remainingFoodQuantity, data.totalFoodCount);
                }
                setDropHint(data.message || "投餵失敗，請確認飼料庫存。", true);
            }
        } catch {
            setDropHint("連線異常，本次投餵未扣減飼料。", true);
            refreshModeButtonsUi();
        }
    }

    // 觸發剛完成的操作特效（餵食／裝飾／改名）
    if (animationEvent === "feed_all") {
        scatterPellets(Math.min(12, Math.max(5, state.fishes.length)));
    } else if (animationEvent.startsWith("feed:")) {
        const targetId = Number(animationEvent.split(":")[1]);
        const targetFish = state.fishes.find((f) => f.id === targetId);
        if (targetFish) {
            scatterPellets(4, targetFish.x, targetFish.y);
            addPopup(targetFish.x, targetFish.y - targetFish.radius - 10, `${targetFish.nickname} 開心吃飽！`, "#ffd166");
        } else {
            scatterPellets(4);
        }
    } else if (animationEvent.startsWith("decorate:")) {
        addRipple(WIDTH / 2, HEIGHT / 2, 130, "rgba(124, 231, 255, 0.55)");
        addPopup(WIDTH / 2, HEIGHT / 2, "新魚池裝飾已就位！", "#7ce7ff");
    } else if (animationEvent.startsWith("rename:")) {
        const targetId = Number(animationEvent.split(":")[1]);
        const targetFish = state.fishes.find((f) => f.id === targetId);
        if (targetFish) {
            addPopup(targetFish.x, targetFish.y - targetFish.radius - 10, `你好，${targetFish.nickname}！`, "#ffffff");
        }
    }

    function toCanvasCoords(clientX, clientY) {
        const rect = canvas.getBoundingClientRect();
        return {
            x: (clientX - rect.left) * (WIDTH / rect.width),
            y: (clientY - rect.top) * (HEIGHT / rect.height)
        };
    }

    canvas.addEventListener("pointermove", (e) => {
        const pos = toCanvasCoords(e.clientX, e.clientY);
        state.pointer.x = pos.x;
        state.pointer.y = pos.y;
        state.pointer.active = true;
    });

    canvas.addEventListener("pointerleave", () => {
        state.pointer.active = false;
        state.hoveredFishId = null;
    });

    canvas.addEventListener("pointerdown", (e) => {
        if (e.pointerType === "mouse" && e.button !== 0) return;
        const pos = toCanvasCoords(e.clientX, e.clientY);

        const selectedFoodType = getSelectedFoodType();
        if (selectedFoodType !== null) {
            dropSinglePellet(pos.x, pos.y, selectedFoodType);
            return;
        }

        addRipple(pos.x, pos.y, 70, "rgba(255, 248, 238, 0.6)");

        // 附近魚群朝點擊漣漪游過來互動
        for (const f of state.fishes) {
            const dx = pos.x - f.x;
            const dy = pos.y - f.y;
            const dist = Math.hypot(dx, dy);
            if (dist > 15 && dist < 340) {
                const targetAngle = Math.atan2(dy, dx);
                f.vx = Math.cos(targetAngle) * (f.baseSpeed * 1.35);
                f.vy = Math.sin(targetAngle) * (f.baseSpeed * 1.35);
                f.turnTimer = 1.6;
            }
        }
    });

    function drawBackground() {
        const grad = ctx.createRadialGradient(WIDTH / 2, HEIGHT / 2, 30, WIDTH / 2, HEIGHT / 2, WIDTH * 0.65);
        grad.addColorStop(0, "#126b96");
        grad.addColorStop(1, "#072b44");
        ctx.fillStyle = grad;
        ctx.fillRect(0, 0, WIDTH, HEIGHT);

        // 柔和池底光斑
        for (const c of state.caustics) {
            const alpha = 0.04 + Math.sin(c.phase) * 0.02;
            ctx.beginPath();
            ctx.arc(c.x, c.y, c.r, 0, Math.PI * 2);
            ctx.fillStyle = `rgba(173, 232, 244, ${alpha})`;
            ctx.fill();
        }
    }

    // 下層裝飾（在魚群下方繪製）：水草、琉璃夜光石
    function drawBottomDecorations() {
        const sway = reducedMotion.matches ? 0 : Math.sin(state.time * 1.7);

        if (equipped.has("water_plants")) {
            const clusters = [
                { x: 64, y: HEIGHT - 16, blades: 5, scale: 1.0 },
                { x: 138, y: HEIGHT - 12, blades: 4, scale: 0.85 },
                { x: WIDTH - 95, y: HEIGHT - 14, blades: 5, scale: 1.05 },
                { x: WIDTH - 170, y: HEIGHT - 12, blades: 3, scale: 0.8 }
            ];
            for (const c of clusters) {
                for (let b = 0; b < c.blades; b++) {
                    const offset = (b - (c.blades - 1) / 2) * 11;
                    const h = (52 + (b % 2) * 18) * c.scale;
                    ctx.beginPath();
                    ctx.moveTo(c.x + offset, c.y);
                    ctx.quadraticCurveTo(
                        c.x + offset + sway * 12 + (b - 2) * 4,
                        c.y - h * 0.55,
                        c.x + offset + sway * 18 + (b - 2) * 6,
                        c.y - h
                    );
                    ctx.strokeStyle = b % 2 === 0 ? "rgba(45, 165, 118, 0.72)" : "rgba(29, 131, 96, 0.8)";
                    ctx.lineWidth = 6 * c.scale;
                    ctx.lineCap = "round";
                    ctx.stroke();
                }
            }
        }

        if (equipped.has("glowing_coral")) {
            const stones = [
                { x: 255, y: HEIGHT - 54, r: 16 },
                { x: 282, y: HEIGHT - 42, r: 11 },
                { x: WIDTH - 265, y: 78, r: 14 },
                { x: WIDTH - 240, y: 92, r: 9 }
            ];
            const glowPulse = reducedMotion.matches ? 0.32 : 0.25 + Math.sin(state.time * 2.4) * 0.09;
            for (const s of stones) {
                const aura = ctx.createRadialGradient(s.x, s.y, 2, s.x, s.y, s.r * 3.1);
                aura.addColorStop(0, `rgba(124, 231, 255, ${glowPulse})`);
                aura.addColorStop(1, "rgba(124, 231, 255, 0)");
                ctx.fillStyle = aura;
                ctx.beginPath();
                ctx.arc(s.x, s.y, s.r * 3.1, 0, Math.PI * 2);
                ctx.fill();

                ctx.beginPath();
                ctx.ellipse(s.x, s.y, s.r, s.r * 0.72, -0.25, 0, Math.PI * 2);
                ctx.fillStyle = "#56c4d8";
                ctx.fill();
                ctx.beginPath();
                ctx.ellipse(s.x - s.r * 0.25, s.y - s.r * 0.2, s.r * 0.35, s.r * 0.22, -0.3, 0, Math.PI * 2);
                ctx.fillStyle = "#c8f6ff";
                ctx.fill();
            }
        }
    }

    // 上層裝飾（在魚群上方繪製）：浮萍睡蓮、石燈籠、朱紅鳥居、和風拱橋
    function drawTopDecorations() {
        if (equipped.has("lotus_pads")) {
            const pads = [
                { x: 185, y: 86, r: 28, notch: 0.4, flower: true },
                { x: 228, y: 112, r: 20, notch: 2.2, flower: false },
                { x: WIDTH - 190, y: HEIGHT - 96, r: 30, notch: 3.6, flower: true },
                { x: WIDTH - 142, y: HEIGHT - 72, r: 21, notch: 1.2, flower: false }
            ];
            for (const p of pads) {
                ctx.save();
                ctx.translate(p.x, p.y);
                ctx.beginPath();
                ctx.moveTo(0, 0);
                ctx.arc(0, 0, p.r, p.notch + 0.35, p.notch + Math.PI * 2 - 0.35);
                ctx.closePath();
                ctx.fillStyle = "#1d8360";
                ctx.fill();
                ctx.strokeStyle = "rgba(167, 243, 208, 0.45)";
                ctx.lineWidth = 1.5;
                ctx.stroke();

                if (p.flower) {
                    for (let k = 0; k < 6; k++) {
                        ctx.save();
                        ctx.rotate((Math.PI * 2 * k) / 6);
                        ctx.beginPath();
                        ctx.ellipse(7, 0, 7, 3.5, 0, 0, Math.PI * 2);
                        ctx.fillStyle = "#ffe5ec";
                        ctx.fill();
                        ctx.restore();
                    }
                    ctx.beginPath();
                    ctx.arc(0, 0, 4, 0, Math.PI * 2);
                    ctx.fillStyle = "#ffd166";
                    ctx.fill();
                }
                ctx.restore();
            }
        }

        if (equipped.has("bamboo_bridge")) {
            ctx.save();
            ctx.translate(78, 128);
            ctx.rotate(-0.42);
            // 橋影
            ctx.fillStyle = "rgba(7, 24, 43, 0.38)";
            ctx.fillRect(-75, -18, 150, 48);
            // 木橋面
            ctx.fillStyle = "#b07d4f";
            ctx.fillRect(-75, -26, 150, 44);
            ctx.strokeStyle = "#7a5230";
            ctx.lineWidth = 2;
            for (let x = -65; x <= 65; x += 16) {
                ctx.beginPath();
                ctx.moveTo(x, -26);
                ctx.lineTo(x, 18);
                ctx.stroke();
            }
            // 朱紅欄杆
            ctx.fillStyle = "#c43b27";
            ctx.fillRect(-78, -30, 156, 7);
            ctx.fillRect(-78, 15, 156, 7);
            ctx.fillStyle = "#ffd166";
            for (const px of [-72, 0, 72]) {
                ctx.beginPath();
                ctx.arc(px, -26.5, 4, 0, Math.PI * 2);
                ctx.arc(px, 18.5, 4, 0, Math.PI * 2);
                ctx.fill();
            }
            ctx.restore();
        }

        if (equipped.has("red_torii")) {
            const tx = WIDTH / 2;
            const ty = 46;
            ctx.save();
            ctx.translate(tx, ty);
            // 水面倒影
            ctx.fillStyle = "rgba(196, 59, 39, 0.16)";
            ctx.fillRect(-52, 26, 104, 18);
            // 兩側紅柱
            ctx.fillStyle = "#c43b27";
            ctx.fillRect(-44, -6, 11, 34);
            ctx.fillRect(33, -6, 11, 34);
            // 橫樑
            ctx.fillRect(-54, 4, 108, 7);
            ctx.fillStyle = "#9a3420";
            ctx.fillRect(-62, -12, 124, 10);
            ctx.fillStyle = "#141e2b";
            ctx.fillRect(-66, -15, 132, 4);
            // 中央牌匾
            ctx.fillStyle = "#ffd166";
            ctx.fillRect(-7, -3, 14, 12);
            ctx.restore();
        }

        if (equipped.has("stone_lantern")) {
            const lx = WIDTH - 66;
            const ly = 72;
            const glow = reducedMotion.matches ? 0.34 : 0.28 + Math.sin(state.time * 2.1) * 0.08;
            const halo = ctx.createRadialGradient(lx, ly, 4, lx, ly, 76);
            halo.addColorStop(0, `rgba(255, 209, 102, ${glow})`);
            halo.addColorStop(1, "rgba(255, 209, 102, 0)");
            ctx.fillStyle = halo;
            ctx.beginPath();
            ctx.arc(lx, ly, 76, 0, Math.PI * 2);
            ctx.fill();

            ctx.save();
            ctx.translate(lx, ly);
            ctx.fillStyle = "#9aa5b1";
            ctx.beginPath();
            ctx.arc(0, 0, 22, 0, Math.PI * 2);
            ctx.fill();
            ctx.fillStyle = "#616e7c";
            ctx.beginPath();
            ctx.arc(0, 0, 15, 0, Math.PI * 2);
            ctx.fill();
            ctx.fillStyle = "#ffd166";
            ctx.beginPath();
            ctx.arc(0, 0, 7, 0, Math.PI * 2);
            ctx.fill();
            ctx.restore();
        }

        // 木質祭典池框
        ctx.strokeStyle = "#8d5524";
        ctx.lineWidth = 10;
        ctx.strokeRect(5, 5, WIDTH - 10, HEIGHT - 10);
    }

    function drawFish(f) {
        const pal = f.palette;
        const r = f.radius;
        const wag = reducedMotion.matches ? 0 : Math.sin(f.tailPhase) * 0.32;
        const wave = reducedMotion.matches ? 0 : Math.sin(f.tailPhase * 0.65);

        ctx.save();
        ctx.translate(f.x, f.y);
        ctx.rotate(f.angle);

        if (pal.glow || f.level >= 5) {
            ctx.beginPath();
            ctx.arc(0, 0, r * 1.4, 0, Math.PI * 2);
            ctx.fillStyle = pal.glow || "rgba(255, 209, 102, 0.14)";
            ctx.fill();
        }

        if (f.speciesKey === "crystal_jellyfish") {
            // 琉璃水母：鐘形半透明傘帽＋波浪飄動長觸手
            const pulse = 1 + wave * 0.08;

            // 飄逸觸手（朝向尾端拖曳）
            for (let t = -1.5; t <= 1.5; t += 1) {
                ctx.beginPath();
                ctx.moveTo(-r * 0.1, t * r * 0.24);
                ctx.bezierCurveTo(
                    -r * 0.75, t * r * 0.3 + wave * 6,
                    -r * 1.35, t * r * 0.22 - wave * 8,
                    -r * 1.95, t * r * 0.28 + wave * 6
                );
                ctx.strokeStyle = Math.abs(t) < 1 ? "rgba(233, 167, 239, 0.75)" : "rgba(179, 236, 255, 0.72)";
                ctx.lineWidth = Math.abs(t) < 1 ? 2.4 : 1.6;
                ctx.lineCap = "round";
                ctx.stroke();
            }

            // 鐘狀傘帽
            ctx.beginPath();
            ctx.arc(0, 0, r * 0.88 * pulse, -Math.PI * 0.54, Math.PI * 0.54);
            ctx.quadraticCurveTo(-r * 0.35, r * 0.48 * pulse, -r * 0.18, 0);
            ctx.quadraticCurveTo(-r * 0.35, -r * 0.48 * pulse, 0, -r * 0.88 * pulse);
            ctx.closePath();
            ctx.fillStyle = pal.body;
            ctx.fill();
            ctx.strokeStyle = "rgba(255, 255, 255, 0.78)";
            ctx.lineWidth = 1.6;
            ctx.stroke();

            // 內核微光
            ctx.beginPath();
            ctx.ellipse(r * 0.22, 0, r * 0.34, r * 0.26, 0, 0, Math.PI * 2);
            ctx.fillStyle = "rgba(233, 167, 239, 0.52)";
            ctx.fill();
        } else if (f.speciesKey === "starlight_manta") {
            // 星河魔鬼魚（鬼蝠魟）：寬大展翼胸鰭＋星點＋細長尾
            const flap = wave * 0.16;

            // 水底陰影
            ctx.beginPath();
            ctx.ellipse(-2, 8, r * 0.9, r * 1.15, 0, 0, Math.PI * 2);
            ctx.fillStyle = "rgba(0, 14, 30, 0.32)";
            ctx.fill();

            // 細長鞭尾
            ctx.beginPath();
            ctx.moveTo(-r * 0.75, 0);
            ctx.quadraticCurveTo(-r * 1.45, wave * 7, -r * 2.1, -wave * 5);
            ctx.strokeStyle = pal.body;
            ctx.lineWidth = 2.6;
            ctx.lineCap = "round";
            ctx.stroke();

            // 菱形展翼雙胸鰭
            ctx.beginPath();
            ctx.moveTo(r * 0.88, 0);
            ctx.quadraticCurveTo(r * 0.32, -r * (1.28 + flap), -r * 0.28, -r * (1.42 + flap));
            ctx.quadraticCurveTo(-r * 0.52, -r * 0.5, -r * 0.88, 0);
            ctx.quadraticCurveTo(-r * 0.52, r * 0.5, -r * 0.28, r * (1.42 + flap));
            ctx.quadraticCurveTo(r * 0.32, r * (1.28 + flap), r * 0.88, 0);
            ctx.closePath();
            ctx.fillStyle = pal.body;
            ctx.fill();
            ctx.strokeStyle = "rgba(124, 231, 255, 0.65)";
            ctx.lineWidth = 1.6;
            ctx.stroke();

            // 頭鰭
            ctx.fillStyle = pal.fin;
            ctx.beginPath();
            ctx.ellipse(r * 0.84, -r * 0.22, r * 0.24, r * 0.09, -0.25, 0, Math.PI * 2);
            ctx.ellipse(r * 0.84, r * 0.22, r * 0.24, r * 0.09, 0.25, 0, Math.PI * 2);
            ctx.fill();

            // 背部星河光點
            const stars = [
                { x: 0.2, y: -0.35, s: 2.2, c: pal.accent },
                { x: -0.05, y: -0.68, s: 1.8, c: pal.spot2 },
                { x: 0.2, y: 0.35, s: 2.2, c: pal.accent },
                { x: -0.05, y: 0.68, s: 1.8, c: pal.spot2 },
                { x: -0.22, y: 0, s: 2.4, c: "#ffffff" },
                { x: 0.42, y: 0, s: 1.6, c: pal.accent }
            ];
            for (const st of stars) {
                ctx.beginPath();
                ctx.arc(r * st.x, r * st.y, st.s, 0, Math.PI * 2);
                ctx.fillStyle = st.c;
                ctx.fill();
            }

            // 雙眼
            ctx.fillStyle = "#ffffff";
            ctx.beginPath();
            ctx.arc(r * 0.62, -r * 0.28, 2.2, 0, Math.PI * 2);
            ctx.arc(r * 0.62, r * 0.28, 2.2, 0, Math.PI * 2);
            ctx.fill();
        } else if (f.speciesKey === "blue_angelfish") {
            // 藍紋神仙魚：優雅菱形身軀＋長飄逸上下翼鰭＋深藍縱紋
            ctx.beginPath();
            ctx.ellipse(-2, 6, r * 0.85, r * 0.55, 0, 0, Math.PI * 2);
            ctx.fillStyle = "rgba(0, 18, 36, 0.26)";
            ctx.fill();

            // 長絲上下翼鰭
            ctx.fillStyle = pal.fin;
            ctx.beginPath();
            ctx.moveTo(r * 0.2, -r * 0.35);
            ctx.quadraticCurveTo(-r * 0.4, -r * 1.35, -r * 1.15, -r * (1.25 + wag * 0.4));
            ctx.quadraticCurveTo(-r * 0.6, -r * 0.65, -r * 0.5, -r * 0.15);
            ctx.closePath();
            ctx.fill();

            ctx.beginPath();
            ctx.moveTo(r * 0.2, r * 0.35);
            ctx.quadraticCurveTo(-r * 0.4, r * 1.35, -r * 1.15, r * (1.25 - wag * 0.4));
            ctx.quadraticCurveTo(-r * 0.6, r * 0.65, -r * 0.5, r * 0.15);
            ctx.closePath();
            ctx.fill();

            // 尾鰭
            ctx.save();
            ctx.translate(-r * 0.72, 0);
            ctx.rotate(wag);
            ctx.beginPath();
            ctx.moveTo(0, 0);
            ctx.lineTo(-r * 0.72, -r * 0.48);
            ctx.quadraticCurveTo(-r * 0.42, 0, -r * 0.72, r * 0.48);
            ctx.closePath();
            ctx.fillStyle = pal.fin;
            ctx.fill();
            ctx.restore();

            // 菱形銀藍身體
            ctx.beginPath();
            ctx.moveTo(r * 0.95, 0);
            ctx.quadraticCurveTo(r * 0.1, -r * 0.78, -r * 0.78, 0);
            ctx.quadraticCurveTo(r * 0.1, r * 0.78, r * 0.95, 0);
            ctx.closePath();
            ctx.fillStyle = pal.body;
            ctx.fill();

            // 深藍條紋
            ctx.strokeStyle = pal.accent;
            ctx.lineWidth = Math.max(2.5, r * 0.15);
            for (const sx of [0.35, -0.05, -0.42]) {
                const halfH = r * (0.58 - Math.abs(sx) * 0.65);
                ctx.beginPath();
                ctx.moveTo(r * sx, -halfH);
                ctx.lineTo(r * sx, halfH);
                ctx.stroke();
            }

            // 眼睛
            ctx.fillStyle = "#141e2b";
            ctx.beginPath();
            ctx.arc(r * 0.55, -r * 0.14, 2.2, 0, Math.PI * 2);
            ctx.arc(r * 0.55, r * 0.14, 2.2, 0, Math.PI * 2);
            ctx.fill();
        } else if (f.speciesKey === "betta_splendens") {
            // 紅白半月鬥魚：超華麗大扇形半月紗尾
            ctx.beginPath();
            ctx.ellipse(-4, 6, r * 1.05, r * 0.52, 0, 0, Math.PI * 2);
            ctx.fillStyle = "rgba(0, 18, 36, 0.28)";
            ctx.fill();

            // 雙層半月大紗尾
            ctx.save();
            ctx.translate(-r * 0.62, 0);
            ctx.rotate(wag * 1.15);
            ctx.beginPath();
            ctx.moveTo(0, 0);
            ctx.arc(-r * 0.12, 0, r * 1.28, Math.PI * 0.56, Math.PI * 1.44);
            ctx.closePath();
            ctx.fillStyle = pal.fin;
            ctx.fill();

            ctx.beginPath();
            ctx.moveTo(0, 0);
            ctx.arc(-r * 0.08, 0, r * 0.96, Math.PI * 0.64, Math.PI * 1.36);
            ctx.closePath();
            ctx.fillStyle = pal.accent;
            ctx.fill();

            ctx.beginPath();
            ctx.moveTo(0, 0);
            ctx.arc(-r * 0.04, 0, r * 0.62, Math.PI * 0.72, Math.PI * 1.28);
            ctx.closePath();
            ctx.fillStyle = pal.spot2;
            ctx.fill();
            ctx.restore();

            // 飄逸胸鰭
            ctx.fillStyle = pal.accent;
            ctx.beginPath();
            ctx.ellipse(r * 0.08, -r * 0.64, r * 0.45, r * 0.22, -0.45, 0, Math.PI * 2);
            ctx.ellipse(r * 0.08, r * 0.64, r * 0.45, r * 0.22, 0.45, 0, Math.PI * 2);
            ctx.fill();

            // 修長紅身
            ctx.beginPath();
            ctx.ellipse(r * 0.12, 0, r * 0.85, r * 0.42, 0, 0, Math.PI * 2);
            ctx.fillStyle = pal.body;
            ctx.fill();

            ctx.fillStyle = "#141e2b";
            ctx.beginPath();
            ctx.arc(r * 0.62, -r * 0.16, 2.1, 0, Math.PI * 2);
            ctx.arc(r * 0.62, r * 0.16, 2.1, 0, Math.PI * 2);
            ctx.fill();
        } else {
            // 金魚 / 蘭壽 / 小丑魚 / 紅蓮燈 / 錦鯉 基底造型
            ctx.beginPath();
            ctx.ellipse(-2, 6, r * 0.92, r * 0.48, 0, 0, Math.PI * 2);
            ctx.fillStyle = "rgba(0, 18, 36, 0.28)";
            ctx.fill();

            // 尾鰭
            ctx.save();
            ctx.translate(-r * 0.82, 0);
            ctx.rotate(wag);
            ctx.beginPath();
            ctx.moveTo(0, 0);
            ctx.lineTo(-r * 0.95, -r * 0.56);
            ctx.quadraticCurveTo(-r * 0.62, 0, -r * 0.95, r * 0.56);
            ctx.closePath();
            ctx.fillStyle = pal.fin;
            ctx.fill();
            if (f.speciesKey === "clownfish") {
                ctx.strokeStyle = pal.stripeEdge;
                ctx.lineWidth = 1.5;
                ctx.stroke();
            }
            ctx.restore();

            // 胸鰭
            ctx.fillStyle = pal.fin;
            ctx.beginPath();
            ctx.ellipse(r * 0.1, -r * 0.54, r * 0.34, r * 0.17, -0.5, 0, Math.PI * 2);
            ctx.ellipse(r * 0.1, r * 0.54, r * 0.34, r * 0.17, 0.5, 0, Math.PI * 2);
            ctx.fill();

            // 魚身
            ctx.beginPath();
            const bodyRy = f.speciesKey === "chubby_ranchu"
                ? r * 0.68
                : f.speciesKey === "neon_tetra"
                    ? r * 0.38
                    : r * 0.52;
            ctx.ellipse(0, 0, r, bodyRy, 0, 0, Math.PI * 2);
            ctx.fillStyle = pal.body;
            ctx.fill();

            // 各品種專屬花紋
            if (f.speciesKey === "clownfish") {
                // 三道經典黑白鑲邊條紋
                for (const sx of [0.42, -0.04, -0.5]) {
                    const barH = bodyRy * (1 - Math.abs(sx) * 0.42);
                    ctx.fillStyle = pal.stripeEdge;
                    ctx.fillRect(r * sx - 3.6, -barH, 7.2, barH * 2);
                    ctx.fillStyle = pal.accent;
                    ctx.fillRect(r * sx - 2.1, -barH, 4.2, barH * 2);
                }
            } else if (f.speciesKey === "neon_tetra") {
                // 尾段霓虹紅 + 貫穿全身電光藍帶
                ctx.beginPath();
                ctx.ellipse(-r * 0.36, 0, r * 0.52, bodyRy * 0.72, 0, 0, Math.PI * 2);
                ctx.fillStyle = pal.tailGlow;
                ctx.fill();
                ctx.beginPath();
                ctx.moveTo(r * 0.75, -bodyRy * 0.12);
                ctx.lineTo(-r * 0.58, -bodyRy * 0.12);
                ctx.strokeStyle = pal.accent;
                ctx.lineWidth = Math.max(3, r * 0.24);
                ctx.lineCap = "round";
                ctx.stroke();
            } else if (f.speciesKey === "showa_koi" || f.speciesKey === "golden_omamori_koi") {
                ctx.fillStyle = pal.accent;
                ctx.beginPath();
                ctx.arc(r * 0.3, -r * 0.12, r * 0.24, 0, Math.PI * 2);
                ctx.arc(-r * 0.24, r * 0.12, r * 0.22, 0, Math.PI * 2);
                ctx.fill();
                if (pal.spot2) {
                    ctx.fillStyle = pal.spot2;
                    ctx.beginPath();
                    ctx.arc(-r * 0.02, -r * 0.14, r * 0.17, 0, Math.PI * 2);
                    ctx.fill();
                }
                // 錦鯉觸鬚
                ctx.strokeStyle = pal.fin;
                ctx.lineWidth = 1.4;
                ctx.beginPath();
                ctx.moveTo(r * 0.9, -r * 0.14);
                ctx.quadraticCurveTo(r * 1.12, -r * 0.32, r * 1.18, -r * 0.22);
                ctx.moveTo(r * 0.9, r * 0.14);
                ctx.quadraticCurveTo(r * 1.12, r * 0.32, r * 1.18, r * 0.22);
                ctx.stroke();
            } else if (f.speciesKey === "chubby_ranchu") {
                ctx.fillStyle = pal.accent;
                ctx.beginPath();
                ctx.arc(-r * 0.08, 0, r * 0.3, 0, Math.PI * 2);
                ctx.fill();
            } else {
                ctx.fillStyle = pal.accent;
                ctx.beginPath();
                ctx.ellipse(r * 0.16, 0, r * 0.32, r * 0.16, 0, 0, Math.PI * 2);
                ctx.fill();
            }

            // 眼睛
            ctx.fillStyle = "#141e2b";
            ctx.beginPath();
            ctx.arc(r * 0.58, -r * 0.2, Math.max(1.8, r * 0.1), 0, Math.PI * 2);
            ctx.arc(r * 0.58, r * 0.2, Math.max(1.8, r * 0.1), 0, Math.PI * 2);
            ctx.fill();
        }

        ctx.restore();

        // 懸停檢視魚隻資訊浮標
        if (state.hoveredFishId === f.id) {
            const label = `${f.nickname} Lv.${f.level} ・ 飽食 ${f.hunger}%`;
            ctx.save();
            ctx.font = "600 13px 'Noto Sans TC', system-ui, sans-serif";
            const textW = ctx.measureText(label).width;
            const padX = 10;
            const boxW = textW + padX * 2;
            const boxH = 26;
            const bx = Math.max(14, Math.min(WIDTH - boxW - 14, f.x - boxW / 2));
            const by = Math.max(14, f.y - r - 36);

            ctx.fillStyle = "rgba(7, 24, 43, 0.86)";
            ctx.beginPath();
            ctx.roundRect(bx, by, boxW, boxH, 13);
            ctx.fill();
            ctx.strokeStyle = "rgba(255, 209, 102, 0.65)";
            ctx.lineWidth = 1.2;
            ctx.stroke();

            ctx.fillStyle = "#ffffff";
            ctx.textAlign = "center";
            ctx.textBaseline = "middle";
            ctx.fillText(label, bx + boxW / 2, by + boxH / 2);
            ctx.restore();
        }
    }

    function update(dt) {
        state.time += dt;
        const speedMult = reducedMotion.matches ? 0.35 : 1.0;

        for (const c of state.caustics) {
            c.x = (c.x + c.vx * dt * speedMult + WIDTH) % WIDTH;
            c.y = (c.y + c.vy * dt * speedMult + HEIGHT) % HEIGHT;
            c.phase += dt * 1.1;
        }

        state.hoveredFishId = null;
        let closestDist = 42;

        for (const f of state.fishes) {
            f.turnTimer -= dt;

            // 若池面有飼料顆粒，優先朝最近一顆游去吃掉
            let targetPellet = null;
            let nearestPelletDist = Infinity;
            for (const pellet of state.pellets) {
                const d = Math.hypot(pellet.x - f.x, pellet.y - f.y);
                if (d < nearestPelletDist) {
                    nearestPelletDist = d;
                    targetPellet = pellet;
                }
            }

            if (targetPellet && nearestPelletDist < (targetPellet.visualOnly ? 360 : 960)) {
                const targetAngle = Math.atan2(targetPellet.y - f.y, targetPellet.x - f.x);
                f.vx = Math.cos(targetAngle) * (f.baseSpeed * 1.65);
                f.vy = Math.sin(targetAngle) * (f.baseSpeed * 1.65);
                if (nearestPelletDist < f.radius + targetPellet.r + 5) {
                    const idx = state.pellets.indexOf(targetPellet);
                    if (idx >= 0) state.pellets.splice(idx, 1);
                    addRipple(targetPellet.x, targetPellet.y, 38, "rgba(255, 209, 102, 0.78)");
                    if (targetPellet.visualOnly) {
                        addPopup(f.x, f.y - f.radius - 6, "♥", "#ffd166");
                    } else {
                        consumeDroppedPellet(f, targetPellet);
                    }
                }
            } else if (f.turnTimer <= 0) {
                f.turnTimer = randomRange(1.5, 3.8);
                const nextAngle = Math.atan2(f.vy, f.vx) + randomRange(-0.85, 0.85);
                f.vx = Math.cos(nextAngle) * f.baseSpeed;
                f.vy = Math.sin(nextAngle) * f.baseSpeed;
            }

            f.x += f.vx * dt * speedMult;
            f.y += f.vy * dt * speedMult;

            // 柔軟邊界折返，確保愛魚都在魚池內活動
            const margin = f.radius + 24;
            if (f.x < margin) {
                f.x = margin;
                f.vx = Math.abs(f.vx);
            } else if (f.x > WIDTH - margin) {
                f.x = WIDTH - margin;
                f.vx = -Math.abs(f.vx);
            }
            if (f.y < margin) {
                f.y = margin;
                f.vy = Math.abs(f.vy);
            } else if (f.y > HEIGHT - margin) {
                f.y = HEIGHT - margin;
                f.vy = -Math.abs(f.vy);
            }

            f.angle = Math.atan2(f.vy, f.vx);
            f.tailPhase += dt * (6 + f.baseSpeed * 0.05) * speedMult;

            if (state.pointer.active) {
                const pointerDist = Math.hypot(state.pointer.x - f.x, state.pointer.y - f.y);
                if (pointerDist < Math.max(closestDist, f.radius + 14)) {
                    closestDist = pointerDist;
                    state.hoveredFishId = f.id;
                }
            }
        }

        for (let i = state.ripples.length - 1; i >= 0; i--) {
            const r = state.ripples[i];
            r.r += 56 * dt;
            r.alpha -= 0.85 * dt;
            if (r.alpha <= 0 || r.r >= r.maxRadius) state.ripples.splice(i, 1);
        }

        for (let i = state.popups.length - 1; i >= 0; i--) {
            const p = state.popups[i];
            p.y -= 28 * dt;
            p.life -= dt;
            if (p.life <= 0) state.popups.splice(i, 1);
        }
    }

    function render() {
        drawBackground();
        drawBottomDecorations();

        // 水波紋
        for (const r of state.ripples) {
            ctx.beginPath();
            ctx.arc(r.x, r.y, r.r, 0, Math.PI * 2);
            ctx.strokeStyle = r.color;
            ctx.globalAlpha = Math.max(0, r.alpha);
            ctx.lineWidth = 2;
            ctx.stroke();
            ctx.globalAlpha = 1;
        }

        // 飼料顆粒（區分基礎魚糧與特選錦鯉御膳）
        for (const pellet of state.pellets) {
            const bob = reducedMotion.matches ? 0 : Math.sin(state.time * 4 + pellet.bobPhase) * 1.5;
            if (pellet.foodType === 1) {
                ctx.beginPath();
                ctx.arc(pellet.x, pellet.y + bob, pellet.r * 1.9, 0, Math.PI * 2);
                ctx.fillStyle = "rgba(255, 209, 102, 0.24)";
                ctx.fill();
            }
            ctx.beginPath();
            ctx.arc(pellet.x, pellet.y + bob, pellet.r, 0, Math.PI * 2);
            ctx.fillStyle = pellet.foodType === 1 ? "#d6492d" : "#e09f1f";
            ctx.fill();
            ctx.strokeStyle = pellet.foodType === 1 ? "#ffd166" : "#fff9eb";
            ctx.lineWidth = pellet.foodType === 1 ? 1.8 : 1.1;
            ctx.stroke();
        }

        for (const f of state.fishes) {
            drawFish(f);
        }

        drawTopDecorations();

        // 投餵模式落點準心預覽
        const previewFoodType = getSelectedFoodType();
        if (previewFoodType !== null && state.pointer.active && getAvailableToDrop(previewFoodType) > 0) {
            const px = Math.max(30, Math.min(WIDTH - 30, state.pointer.x));
            const py = Math.max(30, Math.min(HEIGHT - 30, state.pointer.y));
            ctx.save();
            ctx.beginPath();
            ctx.arc(px, py, 16, 0, Math.PI * 2);
            ctx.setLineDash([4, 4]);
            ctx.strokeStyle = previewFoodType === 1 ? "rgba(255, 209, 102, 0.85)" : "rgba(255, 248, 238, 0.75)";
            ctx.lineWidth = 1.6;
            ctx.stroke();
            ctx.setLineDash([]);

            ctx.beginPath();
            ctx.arc(px, py, previewFoodType === 1 ? 6.5 : 5, 0, Math.PI * 2);
            ctx.fillStyle = previewFoodType === 1 ? "rgba(214, 73, 45, 0.85)" : "rgba(224, 159, 31, 0.85)";
            ctx.fill();
            ctx.restore();
        }

        for (const p of state.popups) {
            ctx.save();
            ctx.globalAlpha = Math.max(0, Math.min(1, p.life));
            ctx.font = "700 16px 'Noto Sans TC', system-ui, sans-serif";
            ctx.textAlign = "center";
            ctx.fillStyle = "rgba(7, 24, 43, 0.72)";
            ctx.fillText(p.text, p.x + 1, p.y + 1);
            ctx.fillStyle = p.color;
            ctx.fillText(p.text, p.x, p.y);
            ctx.restore();
        }
    }

    let lastNow = performance.now();
    function tick(now) {
        const dt = Math.min(0.05, Math.max(0, (now - lastNow) / 1000));
        lastNow = now;
        update(dt);
        render();
        requestAnimationFrame(tick);
    }

    // 掛在魚缸頁且視窗可見時：累計滿 60 秒上報心跳，後端扣除 1% 飽食度並同步更新畫面
    function applyHungerSnapshots(snapshots, updated) {
        if (!Array.isArray(snapshots)) return;
        for (const item of snapshots) {
            const fish = state.fishes.find((f) => f.id === item.id);
            if (fish) {
                fish.hunger = item.hunger;
            }

            const textEl = document.querySelector(`[data-fish-hunger-text="${item.id}"]`);
            if (textEl) {
                textEl.textContent = `${item.hunger}%`;
            }

            const barEl = document.querySelector(`[data-fish-hunger-bar="${item.id}"]`);
            if (barEl) {
                barEl.style.width = `${item.hunger}%`;
                barEl.setAttribute("aria-valuenow", String(item.hunger));
                barEl.classList.remove("bg-success", "bg-warning", "bg-danger");
                if (item.hunger >= 70) barEl.classList.add("bg-success");
                else if (item.hunger >= 40) barEl.classList.add("bg-warning");
                else barEl.classList.add("bg-danger");
            }
        }

        if (pondOnlineStatus && updated) {
            const timeText = new Date().toLocaleTimeString("zh-TW", { hour12: false });
            pondOnlineStatus.textContent = `在線掛網：每 1 分鐘 -1% ｜ 上次同步 ${timeText}`;
        }
    }

    if (heartbeatUrl && antiForgeryToken && state.fishes.length > 0) {
        let visibleSeconds = 0;
        let heartbeatInFlight = false;

        setInterval(async () => {
            if (document.visibilityState !== "visible" || heartbeatInFlight) return;
            visibleSeconds += 1;
            if (visibleSeconds < heartbeatIntervalSec) return;

            visibleSeconds = 0;
            heartbeatInFlight = true;
            try {
                const resp = await fetch(heartbeatUrl, {
                    method: "POST",
                    headers: {
                        "RequestVerificationToken": antiForgeryToken
                    }
                });
                if (resp.ok) {
                    const data = await resp.json();
                    applyHungerSnapshots(data.fishes, Boolean(data.updated));
                }
            } catch {
                // 網路暫時中斷時略過本次，待下次可見滿 1 分鐘再同步
            } finally {
                heartbeatInFlight = false;
            }
        }, 1000);
    }

    requestAnimationFrame(tick);
})();
