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
        golden_omamori_koi: {
            baseRadius: 25,
            minSpeed: 34,
            maxSpeed: 56,
            body: "#f4b63d",
            fin: "#ffd166",
            accent: "#fff4cc",
            spot2: "#d6492d",
            glow: "rgba(255, 209, 102, 0.3)"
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
            state.pellets.push({ x, y, r: randomRange(4, 6), bobPhase: Math.random() * Math.PI * 2 });
            addRipple(x, y, 28, "rgba(255, 209, 102, 0.55)");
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

        ctx.save();
        ctx.translate(f.x, f.y);
        ctx.rotate(f.angle);

        if (pal.glow || f.level >= 5) {
            ctx.beginPath();
            ctx.arc(0, 0, r * 1.35, 0, Math.PI * 2);
            ctx.fillStyle = pal.glow || "rgba(255, 209, 102, 0.14)";
            ctx.fill();
        }

        // 陰影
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
        ctx.restore();

        // 胸鰭
        ctx.fillStyle = pal.fin;
        ctx.beginPath();
        ctx.ellipse(r * 0.1, -r * 0.54, r * 0.34, r * 0.17, -0.5, 0, Math.PI * 2);
        ctx.ellipse(r * 0.1, r * 0.54, r * 0.34, r * 0.17, 0.5, 0, Math.PI * 2);
        ctx.fill();

        // 魚身
        ctx.beginPath();
        const bodyRy = f.speciesKey === "chubby_ranchu" ? r * 0.68 : r * 0.52;
        ctx.ellipse(0, 0, r, bodyRy, 0, 0, Math.PI * 2);
        ctx.fillStyle = pal.body;
        ctx.fill();

        // 花紋
        if (f.speciesKey === "showa_koi" || f.speciesKey === "golden_omamori_koi") {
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

            if (targetPellet && nearestPelletDist < 360) {
                const targetAngle = Math.atan2(targetPellet.y - f.y, targetPellet.x - f.x);
                f.vx = Math.cos(targetAngle) * (f.baseSpeed * 1.55);
                f.vy = Math.sin(targetAngle) * (f.baseSpeed * 1.55);
                if (nearestPelletDist < f.radius + targetPellet.r + 4) {
                    const idx = state.pellets.indexOf(targetPellet);
                    if (idx >= 0) state.pellets.splice(idx, 1);
                    addRipple(targetPellet.x, targetPellet.y, 34, "rgba(255, 209, 102, 0.7)");
                    addPopup(f.x, f.y - f.radius - 6, "♥", "#ffd166");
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

        // 飼料顆粒
        for (const pellet of state.pellets) {
            const bob = reducedMotion.matches ? 0 : Math.sin(state.time * 4 + pellet.bobPhase) * 1.5;
            ctx.beginPath();
            ctx.arc(pellet.x, pellet.y + bob, pellet.r, 0, Math.PI * 2);
            ctx.fillStyle = "#e09f1f";
            ctx.fill();
            ctx.strokeStyle = "#fff9eb";
            ctx.lineWidth = 1;
            ctx.stroke();
        }

        for (const f of state.fishes) {
            drawFish(f);
        }

        drawTopDecorations();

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

    requestAnimationFrame(tick);
})();
