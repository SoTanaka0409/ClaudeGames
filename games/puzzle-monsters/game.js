const BOARD_SIZE = 6;
const COLORS = ['bg-red-500', 'bg-blue-500', 'bg-green-500', 'bg-pink-500', 'bg-purple-500'];
let board = [];
let score = 0;
let selectedCell = null;

// ステージ定義 (属性を追加)
// 難しさは仮の数字。遊びながら調整する（旧: スライム 200/10/4, ゴーレム 500/20/3, ドラゴン 800/25/3）
const stages = [
    { name: "スライム", hp: 150, attack: 15, attackTurn: 3, image: "enemy1.png", element: "water" },
    { name: "ゴーレム", hp: 350, attack: 25, attackTurn: 3, image: "enemy2.png", element: "wood" },
    { name: "ドラゴン", hp: 500, attack: 30, attackTurn: 2, image: "enemy.png", element: "fire" }
];
let currentStageIndex = 0;

// ステージクリア時のHP回復量（全回復はしない）
const STAGE_CLEAR_HEAL = 40;

// 属性の表示用データ (weak = 弱点になるブロックの色)
const ELEMENTS = {
    fire:  { icon: "🔥", name: "炎", weak: "青", weakClass: "text-blue-400", weakColor: "bg-blue-500" },
    water: { icon: "💧", name: "水", weak: "緑", weakClass: "text-green-400", weakColor: "bg-green-500" },
    wood:  { icon: "🌳", name: "木", weak: "赤", weakClass: "text-red-400", weakColor: "bg-red-500" }
};

// パーティクルの色
const BLOCK_HEX = {
    'bg-red-500': '#ef4444', 'bg-blue-500': '#3b82f6', 'bg-green-500': '#22c55e',
    'bg-pink-500': '#ec4899', 'bg-purple-500': '#a855f7', 'bg-stone-500': '#a8a29e'
};

// 「力をためている」警告を同じターンに二重に出さないため
let warnedTurn = -1;

// 物語まわりの状態
let seenPrologue = false;   // プロローグは最初の1回だけ流す
let pinchTimer = null;      // ピンチ時の心臓の音
let pinchLineSaid = false;  // ピンチのセリフはステージごとに1回
const speechTimers = {};

// HP管理変数
let playerMaxHP = 100;
let playerHP = 100;
let playerMaxMP = 100;
let playerMP = 0;
let enemyMaxHP = stages[currentStageIndex].hp;
let enemyHP = enemyMaxHP;

let turnsCount = 0;
let poisonTurns = 0;
let isProcessingTurn = false;
let matchHappenedInTurn = false;
let comboCount = 0;

const boardElement = document.getElementById('game-board');
const scoreElement = document.getElementById('score');

// --- キャラクター画像の白い背景を透明にする ---
// 画像の端からつながっている白だけを消すので、キャラクターの中の白い部分は残る
const spriteCache = {};

function loadSprite(src) {
    return new Promise(resolve => {
        const img = new Image();
        img.onload = () => {
            try {
                const w = img.naturalWidth, h = img.naturalHeight;
                const canvas = document.createElement('canvas');
                canvas.width = w;
                canvas.height = h;
                const ctx = canvas.getContext('2d');
                ctx.drawImage(img, 0, 0);
                const data = ctx.getImageData(0, 0, w, h);
                const px = data.data;
                const isBackground = i => px[i] > 230 && px[i + 1] > 230 && px[i + 2] > 230;
                const visited = new Uint8Array(w * h);
                const stack = [];
                for (let x = 0; x < w; x++) stack.push(x, x + (h - 1) * w);
                for (let y = 0; y < h; y++) stack.push(y * w, y * w + w - 1);
                while (stack.length) {
                    const p = stack.pop();
                    if (visited[p]) continue;
                    visited[p] = 1;
                    const i = p * 4;
                    if (!isBackground(i)) continue;
                    px[i + 3] = 0;
                    const x = p % w, y = (p / w) | 0;
                    if (x > 0) stack.push(p - 1);
                    if (x < w - 1) stack.push(p + 1);
                    if (y > 0) stack.push(p - w);
                    if (y < h - 1) stack.push(p + w);
                }
                ctx.putImageData(data, 0, 0);
                spriteCache[src] = canvas.toDataURL('image/png');
            } catch (e) {
                // ファイルを直接開いたときなど、処理できない場合は元の画像を使う
                spriteCache[src] = src;
            }
            resolve(spriteCache[src]);
        };
        img.onerror = () => { spriteCache[src] = src; resolve(src); };
        img.src = src;
    });
}

function getSprite(src) {
    return spriteCache[src] || src;
}

Promise.all(['player.png', 'enemy.png', 'enemy1.png', 'enemy2.png'].map(loadSprite)).then(() => {
    document.getElementById('player-img').src = getSprite('player.png');
    // 処理が終わる前に戦闘が始まっていた場合は、敵の画像も差し替える
    const enemyImg = document.getElementById('enemy-img');
    const current = stages[currentStageIndex].image;
    if (enemyImg.getAttribute('src') === current) enemyImg.src = getSprite(current);
    drawThumbnail();
});

// PLiCy のサムネイル画像を canvas に描く（タイトル・ブロック・カイとドラゴン）
function drawThumbnail() {
    const canvas = document.getElementById('thumbnail-canvas');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    const W = canvas.width, H = canvas.height;

    const bg = ctx.createLinearGradient(0, 0, 0, H);
    bg.addColorStop(0, '#312e81');
    bg.addColorStop(1, '#0f172a');
    ctx.fillStyle = bg;
    ctx.fillRect(0, 0, W, H);

    // 盤面のブロック
    const colors = ['#ef4444', '#3b82f6', '#22c55e', '#ec4899', '#a855f7'];
    const size = 34, gap = 6;
    const ox = W / 2 - (6 * size + 5 * gap) / 2, oy = 180;
    for (let r = 0; r < 4; r++) {
        for (let c = 0; c < 6; c++) {
            ctx.fillStyle = colors[(r * 7 + c * 3) % colors.length];
            ctx.beginPath();
            if (ctx.roundRect) ctx.roundRect(ox + c * (size + gap), oy + r * (size + gap), size, size, 6);
            else ctx.rect(ox + c * (size + gap), oy + r * (size + gap), size, size);
            ctx.fill();
        }
    }

    const draw = (src, x, y, w, h) => new Promise(resolve => {
        const img = new Image();
        img.onload = () => { ctx.drawImage(img, x, y, w, h); resolve(); };
        img.onerror = resolve;
        img.src = getSprite(src);
    });

    Promise.all([
        draw('player.png', 10, 150, 200, 200),
        draw('enemy.png', W - 250, 110, 250, 250)
    ]).then(() => {
        ctx.textAlign = 'center';
        ctx.shadowColor = 'rgba(99, 102, 241, 0.9)';
        ctx.shadowBlur = 16;
        ctx.fillStyle = '#ffffff';
        ctx.font = '900 56px sans-serif';
        ctx.fillText('パズルモンスターズ', W / 2, 92);
        ctx.shadowBlur = 0;
        ctx.fillStyle = '#e2e8f0';
        ctx.font = 'bold 22px sans-serif';
        ctx.fillText('さらわれた幼なじみを、取り戻せ。', W / 2, 136);
    });
}

// --- Audio System ---
let audioCtx = null;

// 音のオン/オフ（ブラウザに覚えておく。使えない環境では毎回オン）
let soundOn = true;
try { soundOn = localStorage.getItem('pm-sound') !== 'off'; } catch (e) {}

function toggleSound() {
    soundOn = !soundOn;
    try { localStorage.setItem('pm-sound', soundOn ? 'on' : 'off'); } catch (e) {}
    applySoundSetting();
}

function applySoundSetting() {
    document.getElementById('sound-toggle').innerText = soundOn ? '🔊' : '🔇';
    const bgm = document.getElementById('bgm');
    if (bgm) bgm.muted = !soundOn;
}
applySoundSetting();

function initAudio() {
    if (!audioCtx) {
        audioCtx = new (window.AudioContext || window.webkitAudioContext)();
    }
}

function playTone(freq, type, duration, vol = 0.1) {
    if (!audioCtx || !soundOn) return;
    const osc = audioCtx.createOscillator();
    const gainNode = audioCtx.createGain();
    
    osc.type = type;
    osc.frequency.setValueAtTime(freq, audioCtx.currentTime);
    
    gainNode.gain.setValueAtTime(vol, audioCtx.currentTime);
    gainNode.gain.exponentialRampToValueAtTime(0.01, audioCtx.currentTime + duration);
    
    osc.connect(gainNode);
    gainNode.connect(audioCtx.destination);
    
    osc.start();
    osc.stop(audioCtx.currentTime + duration);
}

function playSwapSound() {
    playTone(400, 'sine', 0.1, 0.05);
}

function playMatchSound(combo) {
    const freq = 440 * Math.pow(1.059463, combo * 2); 
    playTone(freq, 'square', 0.15, 0.08);
}

function playDamageSound() {
    playTone(100, 'sawtooth', 0.2, 0.15);
    setTimeout(() => playTone(120, 'sawtooth', 0.2, 0.15), 50);
}

function playHealSound() {
    setTimeout(() => playTone(523.25, 'sine', 0.1, 0.1), 0); 
    setTimeout(() => playTone(659.25, 'sine', 0.1, 0.1), 100); 
    setTimeout(() => playTone(783.99, 'sine', 0.2, 0.1), 200);
}

function playWeakSound() {
    playTone(1318.5, 'square', 0.08, 0.07);
    setTimeout(() => playTone(1760, 'square', 0.15, 0.07), 70);
}

function playWarningSound() {
    playTone(220, 'square', 0.12, 0.08);
    setTimeout(() => playTone(220, 'square', 0.12, 0.08), 180);
}

function playEnemyDefeatSound() {
    playTone(300, 'sawtooth', 0.15, 0.12);
    setTimeout(() => playTone(200, 'sawtooth', 0.2, 0.12), 120);
    setTimeout(() => playTone(90, 'sawtooth', 0.5, 0.15), 260);
}

// ピンチ時の心臓の鼓動（ドクン、ドクン）
function playHeartbeat() {
    playTone(60, 'sine', 0.15, 0.3);
    setTimeout(() => playTone(52, 'sine', 0.18, 0.25), 200);
}

function playGameOverSound() {
    setTimeout(() => playTone(392, 'triangle', 0.4, 0.1), 0);
    setTimeout(() => playTone(311.13, 'triangle', 0.4, 0.1), 400);
    setTimeout(() => playTone(261.63, 'triangle', 0.4, 0.1), 800);
    setTimeout(() => playTone(196, 'triangle', 1.2, 0.12), 1200);
}

function playVictorySound() {
    setTimeout(() => playTone(523.25, 'square', 0.12, 0.08), 0);
    setTimeout(() => playTone(659.25, 'square', 0.12, 0.08), 120);
    setTimeout(() => playTone(783.99, 'square', 0.12, 0.08), 240);
    setTimeout(() => playTone(1046.5, 'square', 0.4, 0.08), 360);
}
// --------------------

function createCell(color) {
    return { color: color, locked: false, burning: false };
}

function initBoard() {
    for (let r = 0; r < BOARD_SIZE; r++) {
        board[r] = [];
        for (let c = 0; c < BOARD_SIZE; c++) {
            board[r][c] = createCell(COLORS[Math.floor(Math.random() * COLORS.length)]);
        }
    }
    renderBoard();
}

function startGame() {
    initAudio();
    const bgm = document.getElementById('bgm');
    if (bgm) {
        bgm.volume = 0.3;
        bgm.play().catch(e => console.log("BGM file not found or autoplay blocked."));
    }

    document.getElementById('title-screen').classList.add('hidden');
    document.getElementById('title-screen').classList.remove('flex');
    document.getElementById('result-screen').classList.add('hidden');
    document.getElementById('result-screen').classList.remove('flex');

    if (!seenPrologue) {
        seenPrologue = true;
        // 初めての人には、プロローグのあとに遊び方を見せてから戦闘へ
        playCutscene(PROLOGUE, () => showHowTo(beginBattle));
    } else {
        beginBattle();
    }
}

let howToOnClose = null;

function showHowTo(onClose = null) {
    howToOnClose = onClose;
    const el = document.getElementById('how-to');
    el.querySelector('.how-to-panel').scrollTop = 0;
    el.classList.remove('hidden');
    el.classList.add('flex');
}

function closeHowTo() {
    const el = document.getElementById('how-to');
    el.classList.add('hidden');
    el.classList.remove('flex');
    const cb = howToOnClose;
    howToOnClose = null;
    if (cb) cb();
}

function beginBattle() {
    const gameScreen = document.getElementById('game-screen');
    gameScreen.classList.remove('hidden', 'gameover-fade');
    gameScreen.classList.add('flex');
    document.getElementById('player-img').classList.remove('anim-player-fall', 'anim-damage', 'anim-attack');

    score = 0;
    currentStageIndex = 0;
    playerHP = playerMaxHP;
    playerMP = 0;
    document.getElementById('score').innerText = score;
    initStage();
}

function showResult(isWin) {
    stopPinch();
    document.getElementById('game-screen').classList.remove('gameover-fade');
    document.getElementById('game-screen').classList.add('hidden');
    document.getElementById('game-screen').classList.remove('flex');
    document.getElementById('result-screen').classList.remove('hidden');
    document.getElementById('result-screen').classList.add('flex');
    
    const title = document.getElementById('result-title');
    if (isWin) {
        title.innerText = "GAME CLEAR!";
        title.className = "text-6xl font-black mb-6 text-yellow-400 drop-shadow-[0_0_10px_rgba(250,204,21,0.8)]";
    } else {
        title.innerText = "GAME OVER...";
        title.className = "text-6xl font-black mb-6 text-red-500 drop-shadow-[0_0_10px_rgba(239,68,68,0.8)]";
    }
    document.getElementById('result-score').innerText = Math.floor(score);

    // 負けたときは「どれだけ惜しかったか」を見せる
    const detail = document.getElementById('result-detail');
    const retryBtn = document.getElementById('retry-btn');
    if (isWin) {
        detail.innerText = `${HEROINE_NAME}を、無事に村へ連れて帰った！`;
        retryBtn.innerText = 'もう一度遊ぶ';
    } else {
        const enemyName = stages[currentStageIndex].name;
        const remainPct = Math.max(1, Math.ceil((enemyHP / enemyMaxHP) * 100));
        const comment = remainPct <= 30 ? 'あと少しだった！' : `${HEROINE_NAME}が待っている…！`;
        detail.innerText = `${STAGE_PLACES[currentStageIndex]}で${enemyName}に敗れた…\n${enemyName}の残りHP ${remainPct}%　${comment}`;
        retryBtn.innerText = 'もう一度挑む';
    }
}

function returnToTitle() {
    const bgm = document.getElementById('bgm');
    if (bgm) {
        bgm.pause();
        bgm.currentTime = 0;
    }
    document.getElementById('result-screen').classList.add('hidden');
    document.getElementById('result-screen').classList.remove('flex');
    document.getElementById('title-screen').classList.remove('hidden');
    document.getElementById('title-screen').classList.add('flex');
}

function initStage() {
    const stageData = stages[currentStageIndex];
    enemyMaxHP = stageData.hp;
    enemyHP = enemyMaxHP;
    poisonTurns = 0;
    turnsCount = 0;
    isProcessingTurn = false;
    matchHappenedInTurn = false;
    comboCount = 0;
    warnedTurn = -1;

    const enemyImg = document.getElementById('enemy-img');
    enemyImg.classList.remove('anim-enemy-defeat', 'anim-enemy-hit', 'anim-damage');
    enemyImg.style.animation = '';
    enemyImg.src = getSprite(stageData.image);
    document.getElementById('enemy-name').innerText = stageData.name;
    const elem = ELEMENTS[stageData.element];
    document.getElementById('enemy-element').innerText = `${elem.icon}${elem.name}`;
    document.getElementById('enemy-weakness').innerHTML = `弱点: <span class="font-bold ${elem.weakClass}">${elem.weak}ブロック</span>`;
    document.getElementById('stage-indicator').innerText = `Stage ${currentStageIndex + 1}/${stages.length}`;
    
    pinchLineSaid = false;
    initBoard();
    updateHP();
    updateMP();
    updateStatusUI();
    showStageIntro();
}

// ステージの始まりに場所と敵を紹介し、セリフを言わせる
function showStageIntro() {
    const stageData = stages[currentStageIndex];
    const intro = document.getElementById('stage-intro');
    document.getElementById('stage-intro-number').innerText = `STAGE ${currentStageIndex + 1}`;
    document.getElementById('stage-intro-place').innerText = STAGE_PLACES[currentStageIndex];
    document.getElementById('stage-intro-enemy').innerText = `${stageData.name}が現れた！`;
    intro.querySelectorAll('.anim-stage-clear').forEach(el => {
        el.classList.remove('anim-stage-clear');
        void el.offsetWidth;
        el.classList.add('anim-stage-clear');
    });
    intro.classList.remove('hidden');
    intro.classList.add('flex');
    isProcessingTurn = true;
    updateMP();

    setTimeout(() => {
        intro.classList.add('hidden');
        intro.classList.remove('flex');
        isProcessingTurn = false;
        updateMP();
        say('enemy', ENEMY_LINES[stageData.name].intro);
        setTimeout(() => say('player', PLAYER_LINES.stageStart[currentStageIndex]), 1300);
    }, 1600);
}

// キャラクターの頭上に吹き出しを出す (who: 'player' | 'enemy')
function say(who, text, duration = 1800) {
    const el = document.getElementById(`${who}-speech`);
    if (!el || !text) return;
    el.innerText = text;
    el.classList.remove('hidden');
    el.style.animation = 'none';
    void el.offsetWidth;
    el.style.animation = '';
    clearTimeout(speechTimers[who]);
    speechTimers[who] = setTimeout(() => el.classList.add('hidden'), duration);
}

// HPが3割以下になったら、画面のふちを赤くして心臓の音を鳴らす
function updatePinch() {
    const inBattle = !document.getElementById('game-screen').classList.contains('hidden');
    const isPinch = inBattle && playerHP > 0 && playerHP <= playerMaxHP * 0.3;
    const vignette = document.getElementById('pinch-vignette');
    if (isPinch) {
        vignette.classList.remove('hidden');
        if (!pinchTimer) {
            playHeartbeat();
            pinchTimer = setInterval(playHeartbeat, 1000);
        }
        if (!pinchLineSaid) {
            pinchLineSaid = true;
            setTimeout(() => say('player', PLAYER_LINES.pinch, 2200), 400);
        }
    } else {
        stopPinch();
    }
}

function stopPinch() {
    document.getElementById('pinch-vignette').classList.add('hidden');
    clearInterval(pinchTimer);
    pinchTimer = null;
}

// HPが0になったとき：画面が灰色になり、主人公が倒れ、スカーフが飛ばされる
function playGameOver() {
    isProcessingTurn = true;
    updateMP();
    stopPinch();
    document.getElementById('game-screen').classList.add('gameover-fade');
    const playerImg = document.getElementById('player-img');
    playerImg.classList.remove('anim-damage', 'anim-attack');
    void playerImg.offsetWidth;
    playerImg.classList.add('anim-player-fall');
    playGameOverSound();
    setTimeout(() => playCutscene(GAMEOVER_SCENES, () => showResult(false)), 2000);
}

function updateHP() {
    document.getElementById('player-hp-bar').style.width = `${Math.max(0, (playerHP / playerMaxHP) * 100)}%`;
    document.getElementById('player-hp-text').innerText = `HP: ${Math.max(0, playerHP)}`;
    
    document.getElementById('enemy-hp-bar').style.width = `${Math.max(0, (enemyHP / enemyMaxHP) * 100)}%`;
    document.getElementById('enemy-hp-text').innerText = `${Math.max(0, enemyHP)} / ${enemyMaxHP}`;
    updatePinch();
}

function updateMP() {
    document.getElementById('player-mp-bar').style.width = `${Math.max(0, (playerMP / playerMaxMP) * 100)}%`;
    document.getElementById('player-mp-text').innerText = `MP: ${Math.max(0, playerMP)}`;
    
    // スキルボタンの状態更新
    const btn1 = document.getElementById('skill-btn-1');
    const btn2 = document.getElementById('skill-btn-2');
    const btn3 = document.getElementById('skill-btn-3');
    
    if (playerMP >= 30 && !isProcessingTurn) { btn1.classList.remove('opacity-50', 'cursor-not-allowed'); } 
    else { btn1.classList.add('opacity-50', 'cursor-not-allowed'); }
    
    if (playerMP >= 40 && !isProcessingTurn) { btn2.classList.remove('opacity-50', 'cursor-not-allowed'); } 
    else { btn2.classList.add('opacity-50', 'cursor-not-allowed'); }
    
    if (playerMP >= 20 && !isProcessingTurn) { btn3.classList.remove('opacity-50', 'cursor-not-allowed'); } 
    else { btn3.classList.add('opacity-50', 'cursor-not-allowed'); }
}

function renderBoard() {
    renderBoardWithDrops(null);
}

function renderBoardWithDrops(dropDistances) {
    boardElement.innerHTML = '';
    for (let r = 0; r < BOARD_SIZE; r++) {
        for (let c = 0; c < BOARD_SIZE; c++) {
            const cellData = board[r][c];
            const cell = document.createElement('div');
            cell.className = `cell ${cellData.color}`;
            
            if (cellData.locked) cell.classList.add('locked');
            if (cellData.burning) cell.classList.add('burning');
            
            cell.dataset.r = r;
            cell.dataset.c = c;
            cell.onclick = () => handleCellClick(r, c, cell);
            
            if (dropDistances && dropDistances[r][c] > 0) {
                cell.style.setProperty('--drop-dist', dropDistances[r][c]);
                cell.classList.add('anim-drop');
            }
            
            boardElement.appendChild(cell);
        }
    }
}

function handleCellClick(r, c, el) {
    if (isProcessingTurn) return;
    if (board[r][c].locked) return; // ロック状態は選択不可
    
    if (!selectedCell) {
        selectedCell = { r, c, el };
        el.classList.add('selected');
    } else {
        const prev = selectedCell;
        selectedCell.el.classList.remove('selected');
        selectedCell = null;

        const dr = Math.abs(prev.r - r);
        const dc = Math.abs(prev.c - c);

        if ((dr === 1 && dc === 0) || (dr === 0 && dc === 1)) {
            // 交換先のセルもロック確認
            if (board[r][c].locked) return;
            swap(prev.r, prev.c, r, c);
        }
    }
}

function swap(r1, c1, r2, c2) {
    // 炎上ギミック処理
    if (board[r1][c1].burning || board[r2][c2].burning) {
        playerHP -= 10;
        if (playerHP < 0) playerHP = 0;
        updateHP();
        showPopup('player-container', '-10', '#ff0000');
        playDamageSound();
        // 炎上ダメージで力尽きた場合（元のコードではゲームが続いてしまっていた）
        if (playerHP === 0) {
            playGameOver();
            return;
        }
    }

    [board[r1][c1], board[r2][c2]] = [board[r2][c2], board[r1][c1]];
    playSwapSound();
    renderBoard();
    isProcessingTurn = true;
    updateMP(); // ボタンを無効化
    setTimeout(processCombos, 300);
}

const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

async function processCombos() {
    let found = false;
    let toRemove = Array.from({length: BOARD_SIZE}, () => Array(BOARD_SIZE).fill(false));

    // 横チェック
    for (let r = 0; r < BOARD_SIZE; r++) {
        for (let c = 0; c < BOARD_SIZE - 2; c++) {
            const c1 = board[r][c] ? board[r][c].color : null;
            const c2 = board[r][c+1] ? board[r][c+1].color : null;
            const c3 = board[r][c+2] ? board[r][c+2].color : null;
            if (c1 && c1 !== 'bg-stone-500' && c1 === c2 && c1 === c3) {
                toRemove[r][c] = toRemove[r][c+1] = toRemove[r][c+2] = true;
                found = true;
            }
        }
    }
    // 縦チェック
    for (let c = 0; c < BOARD_SIZE; c++) {
        for (let r = 0; r < BOARD_SIZE - 2; r++) {
            const c1 = board[r][c] ? board[r][c].color : null;
            const c2 = board[r+1][c] ? board[r+1][c].color : null;
            const c3 = board[r+2][c] ? board[r+2][c].color : null;
            if (c1 && c1 !== 'bg-stone-500' && c1 === c2 && c1 === c3) {
                toRemove[r][c] = toRemove[r+1][c] = toRemove[r+2][c] = true;
                found = true;
            }
        }
    }

    if (!found) {
        if (isProcessingTurn) {
            isProcessingTurn = false;
            comboCount = 0;
            turnsCount++;
            updateStatusUI();
            matchHappenedInTurn = false;
            setTimeout(processTurnEnd, 500);
        }
        return;
    }

    // 岩ブロックの爆風判定
    let newToRemove = Array.from({length: BOARD_SIZE}, () => Array(BOARD_SIZE).fill(false));
    for(let r=0; r<BOARD_SIZE; r++) {
        for(let c=0; c<BOARD_SIZE; c++) {
            newToRemove[r][c] = toRemove[r][c];
        }
    }
    for(let r=0; r<BOARD_SIZE; r++) {
        for(let c=0; c<BOARD_SIZE; c++) {
            if(toRemove[r][c]) {
                const adjs = [[r-1,c], [r+1,c], [r,c-1], [r,c+1]];
                for(let [ar, ac] of adjs) {
                    if (ar >= 0 && ar < BOARD_SIZE && ac >= 0 && ac < BOARD_SIZE) {
                        if (board[ar][ac] && board[ar][ac].color === 'bg-stone-500') {
                            newToRemove[ar][ac] = true;
                        }
                    }
                }
            }
        }
    }
    toRemove = newToRemove;

    // クラスターの抽出
    let clusters = [];
    let visited = Array.from({length: BOARD_SIZE}, () => Array(BOARD_SIZE).fill(false));
    
    function floodFill(r, c, color, currentCluster) {
        if (r < 0 || r >= BOARD_SIZE || c < 0 || c >= BOARD_SIZE) return;
        if (!toRemove[r][c] || visited[r][c] || board[r][c].color !== color) return;
        visited[r][c] = true;
        currentCluster.push({r, c});
        floodFill(r+1, c, color, currentCluster);
        floodFill(r-1, c, color, currentCluster);
        floodFill(r, c+1, color, currentCluster);
        floodFill(r, c-1, color, currentCluster);
    }

    for(let r=0; r<BOARD_SIZE; r++) {
        for(let c=0; c<BOARD_SIZE; c++) {
            if (toRemove[r][c] && !visited[r][c]) {
                let cluster = [];
                floodFill(r, c, board[r][c].color, cluster);
                if (cluster.length > 0) {
                    cluster.color = board[r][c].color; 
                    clusters.push(cluster);
                }
            }
        }
    }

    let totalDamage = 0;
    let totalHeal = 0;
    let totalPoison = 0;
    let hitWeakness = false;
    const weakColor = ELEMENTS[stages[currentStageIndex].element].weakColor;

    for (let cluster of clusters) {
        // 岩ブロックの単独破壊はコンボに含めない
        if (cluster.color !== 'bg-stone-500') {
            comboCount++;
        }
        
        const color = cluster.color;
        if (color === weakColor) hitWeakness = true;
        let damage = 0;
        let healAmount = 0;
        let poisonCount = 0;

        for (let cell of cluster) {
            if (color === 'bg-pink-500') healAmount += 5;
            else if (color === 'bg-purple-500') poisonCount += 1;
            else if (color !== 'bg-stone-500') {
                // 属性ダメージ計算
                const enemyElem = stages[currentStageIndex].element;
                let base = 5;
                if (color === 'bg-red-500') {
                    if (enemyElem === 'wood') base *= 2;
                    else if (enemyElem === 'water') base *= 0.5;
                } else if (color === 'bg-green-500') {
                    if (enemyElem === 'water') base *= 2;
                    else if (enemyElem === 'fire') base *= 0.5;
                } else if (color === 'bg-blue-500') {
                    if (enemyElem === 'fire') base *= 2;
                    else if (enemyElem === 'wood') base *= 0.5;
                }
                damage += base;
            }
            
            // MP回復
            if (color !== 'bg-stone-500') {
                playerMP += 1;
            }
            
            const domCell = boardElement.querySelector(`[data-r="${cell.r}"][data-c="${cell.c}"]`);
            if (domCell) {
                domCell.classList.add('anim-pop');
                spawnParticles(domCell, BLOCK_HEX[color] || '#ffffff');
            }
        }

        const comboMultiplier = 1 + (comboCount > 0 ? (comboCount - 1) * 0.3 : 0);
        totalDamage += damage * comboMultiplier;
        totalHeal += Math.floor(healAmount * comboMultiplier);
        totalPoison += poisonCount;
        
        score += cluster.length * 10 * comboMultiplier;
        matchHappenedInTurn = true;
        
        if (comboCount > 1 && color !== 'bg-stone-500') {
            showBigCombo(comboCount);
        }
        if (color !== 'bg-stone-500') {
            playMatchSound(comboCount);
        } else {
            playDamageSound(); // 岩が壊れる音
        }
        scoreElement.innerText = Math.floor(score);

        await sleep(300);
    }

    if (playerMP > playerMaxMP) playerMP = playerMaxMP;
    updateMP();

    for(let r=0; r<BOARD_SIZE; r++) {
        for(let c=0; c<BOARD_SIZE; c++) {
            if(toRemove[r][c]) {
                board[r][c] = null;
            }
        }
    }

    if (totalHeal > 0) {
        playerHP += totalHeal;
        if (playerHP > playerMaxHP) playerHP = playerMaxHP;
        updateHP();
        playHealSound();
        showPopup('player-container', `+${totalHeal}`, '#33ff33');
    }
    if (totalPoison > 0) {
        poisonTurns += 3;
        updateStatusUI();
    }
    if (totalDamage > 0 && enemyHP > 0) {
        const finalDamage = Math.floor(totalDamage);
        enemyHP -= finalDamage;
        if (enemyHP <= 0) enemyHP = 0;
        updateHP();
        playPlayerAttackAnimation(finalDamage, hitWeakness);
    }

    if (enemyHP === 0) {
        playEnemyDefeatAnimation();
        setTimeout(handleEnemyDefeat, 1500);
        return;
    }

    let dropDistances = dropBlocks();
    renderBoardWithDrops(dropDistances);

    await sleep(400);
    processCombos();
}

function dropBlocks() {
    let dropDistances = Array.from({length: BOARD_SIZE}, () => Array(BOARD_SIZE).fill(0));
    
    for (let c = 0; c < BOARD_SIZE; c++) {
        let writeRow = BOARD_SIZE - 1;
        let nullCount = 0;
        for (let r = BOARD_SIZE - 1; r >= 0; r--) {
            if (board[r][c] === null) {
                nullCount++;
            } else {
                board[writeRow][c] = board[r][c];
                if (writeRow !== r) {
                    board[r][c] = null;
                    dropDistances[writeRow][c] = writeRow - r;
                }
                writeRow--;
            }
        }
        for (let r = writeRow; r >= 0; r--) {
            board[r][c] = createCell(COLORS[Math.floor(Math.random() * COLORS.length)]);
            dropDistances[r][c] = nullCount;
        }
    }
    return dropDistances;
}

function processTurnEnd() {
    if (enemyHP <= 0 || playerHP <= 0) return;

    let delay = 0;

    // 毒ダメージ処理
    if (poisonTurns > 0) {
        poisonTurns--;
        enemyHP -= 10;
        if (enemyHP <= 0) enemyHP = 0;
        updateHP();
        updateStatusUI();
        
        playEnemyDamageAnimation(10, true);
        delay = 800;

        if (enemyHP === 0) {
            playEnemyDefeatAnimation();
            setTimeout(handleEnemyDefeat, 1500);
            return;
        }
    }

    // 敵の攻撃とギミック
    const stageData = stages[currentStageIndex];
    if (turnsCount > 0 && turnsCount % stageData.attackTurn === 0) {
        setTimeout(() => {
            const enemyDamage = stageData.attack;
            playerHP -= enemyDamage;
            if (playerHP <= 0) playerHP = 0;
            updateHP();
            
            playEnemyAttackAnimation(enemyDamage);
            say('enemy', ENEMY_LINES[stageData.name].attack, 1200);

            if (playerHP === 0) {
                isProcessingTurn = true; // 倒れる演出までのあいだ操作させない
                setTimeout(playGameOver, 600);
            } else {
                setTimeout(applyEnemyGimmick, 500);
                updateMP(); // ターン終了時にボタン復帰
            }
        }, delay);
    } else {
        updateMP(); // ターン終了時にボタン復帰
    }
}

function applyEnemyGimmick() {
    const stageData = stages[currentStageIndex];
    let targets = [];
    while(targets.length < 3) {
        let r = Math.floor(Math.random() * BOARD_SIZE);
        let c = Math.floor(Math.random() * BOARD_SIZE);
        if (!targets.some(t => t.r === r && t.c === c) && board[r][c].color !== 'bg-stone-500') {
            targets.push({r, c});
        }
    }
    
    if (stageData.name === "スライム") {
        targets.forEach(t => board[t.r][t.c].locked = true);
        showPopup('enemy-container', '粘液バインド！', '#3b82f6');
        playScreenEffect('ef-slime', '💧');
    } else if (stageData.name === "ゴーレム") {
        targets.forEach(t => {
            board[t.r][t.c].color = 'bg-stone-500';
            board[t.r][t.c].locked = false;
            board[t.r][t.c].burning = false;
        });
        showPopup('enemy-container', '岩石落とし！', '#78716c');
        playScreenEffect('ef-golem', '🪨');
    } else if (stageData.name === "ドラゴン") {
        targets.forEach(t => board[t.r][t.c].burning = true);
        showPopup('enemy-container', '炎上！', '#ef4444');
        playScreenEffect('ef-dragon', '🔥');
    }
    renderBoard();
}

function useSkill(type) {
    if (isProcessingTurn) return;
    
    if (type === 1 && playerMP >= 30) {
        playerMP -= 30;
        updateMP();
        isProcessingTurn = true;
        
        let toRemove = Array.from({length: BOARD_SIZE}, () => Array(BOARD_SIZE).fill(false));
        for(let i=0; i<BOARD_SIZE; i++) {
            toRemove[i][2] = toRemove[i][3] = true;
            toRemove[2][i] = toRemove[3][i] = true;
        }
        say('player', PLAYER_LINES.skill1, 1200);
        showSlashEffect('game-board');
        playScreenEffect('ef-cross');
        playDamageSound();
        executeSkillDestruction(toRemove, 50);
        
    } else if (type === 2 && playerMP >= 40) {
        playerMP -= 40;
        updateMP();
        playerHP += Math.floor(playerMaxHP / 2);
        if (playerHP > playerMaxHP) playerHP = playerMaxHP;
        updateHP();
        playHealSound();
        say('player', PLAYER_LINES.skill2, 1200);
        playScreenEffect('ef-heal');
        showPopup('player-container', 'HEAL!', '#f472b6');
        
    } else if (type === 3 && playerMP >= 20) {
        playerMP -= 20;
        updateMP();
        initBoard();
        playSwapSound();
        say('player', PLAYER_LINES.skill3, 1200);
        playScreenEffect('ef-shuffle');
        showPopup('player-container', 'SHUFFLE!', '#3b82f6');
    }
}

async function executeSkillDestruction(toRemove, extraDamage) {
    for(let r=0; r<BOARD_SIZE; r++) {
        for(let c=0; c<BOARD_SIZE; c++) {
            if(toRemove[r][c]) {
                const domCell = boardElement.querySelector(`[data-r="${r}"][data-c="${c}"]`);
                if (domCell) domCell.classList.add('anim-pop');
            }
        }
    }
    await sleep(300);
    
    for(let r=0; r<BOARD_SIZE; r++) {
        for(let c=0; c<BOARD_SIZE; c++) {
            if(toRemove[r][c]) {
                board[r][c] = null;
            }
        }
    }
    
    if (extraDamage > 0) {
        enemyHP -= extraDamage;
        if (enemyHP < 0) enemyHP = 0;
        updateHP();
        playPlayerAttackAnimation(extraDamage);
    }
    
    if (enemyHP === 0) {
        playEnemyDefeatAnimation();
        setTimeout(handleEnemyDefeat, 1500);
        return;
    }

    let dropDistances = dropBlocks();
    renderBoardWithDrops(dropDistances);
    await sleep(400);
    processCombos();
}

function handleEnemyDefeat() {
    if (currentStageIndex < stages.length - 1) {
        // 演出中は盤面やスキルを操作できないようにする
        isProcessingTurn = true;
        updateMP();

        document.getElementById('stage-clear-title').innerText = `${stages[currentStageIndex].name}を倒した！`;
        const next = stages[currentStageIndex + 1];
        const nextElem = ELEMENTS[next.element];
        document.getElementById('stage-clear-next').innerText = `次の相手：${nextElem.icon}${next.name}（弱点: ${nextElem.weak}ブロック）`;
        const heal = Math.min(STAGE_CLEAR_HEAL, playerMaxHP - playerHP);
        document.getElementById('stage-clear-heal').innerText =
            heal > 0 ? `HPが${heal}回復した！（HP ${playerHP + heal} / ${playerMaxHP}）` : `HPは満タンだ！`;

        const overlay = document.getElementById('stage-clear-overlay');
        // アニメーションを毎回最初から再生する
        overlay.querySelectorAll('.anim-stage-clear').forEach(el => {
            el.classList.remove('anim-stage-clear');
            void el.offsetWidth;
            el.classList.add('anim-stage-clear');
        });
        overlay.classList.remove('hidden');
        overlay.classList.add('flex');
        playVictorySound();
    } else {
        // 最後の敵を倒したらエンディングを流してから結果画面へ
        stopPinch();
        playVictorySound();
        playCutscene(ENDING, () => showResult(true));
    }
}

function goToNextStage() {
    const overlay = document.getElementById('stage-clear-overlay');
    overlay.classList.add('hidden');
    overlay.classList.remove('flex');

    currentStageIndex++;
    playerHP = Math.min(playerMaxHP, playerHP + STAGE_CLEAR_HEAL);
    initStage();
}

function updateStatusUI() {
    const statusEl = document.getElementById('enemy-status');
    if (statusEl) {
        if (poisonTurns > 0) {
            statusEl.innerText = `毒(${poisonTurns})`;
        } else {
            statusEl.innerText = '';
        }
    }
    const turnEl = document.getElementById('turn-counter');
    if (turnEl) turnEl.innerText = `Turn: ${turnsCount}`;

    // 敵の攻撃までの残りターン (processTurnEnd の攻撃判定と同じ周期)
    const badgeEl = document.getElementById('enemy-attack-badge');
    const wrapEl = document.getElementById('enemy-img-wrap');
    const warningEl = document.getElementById('enemy-warning');
    if (badgeEl) {
        const stageData = stages[currentStageIndex];
        const remaining = stageData.attackTurn - (turnsCount % stageData.attackTurn);
        badgeEl.innerText = `⚔${remaining}`;
        if (remaining === 1) {
            badgeEl.classList.add('danger');
            wrapEl.classList.add('charging');
            warningEl.innerText = `⚠ ${stageData.name}が力をためている…！`;
            if (warnedTurn !== turnsCount) {
                warnedTurn = turnsCount;
                playWarningSound();
                say('enemy', ENEMY_LINES[stageData.name].charge, 2200);
            }
        } else {
            badgeEl.classList.remove('danger');
            wrapEl.classList.remove('charging');
            warningEl.innerText = '';
        }
    }
}

// extraClass に 'popup-center ...' を渡すと、中央ぞろえの大きな表示になる
function showPopup(containerId, text, color, extraClass = '') {
    const container = document.getElementById(containerId);
    if (!container) return;
    const popup = document.createElement('div');
    popup.className = extraClass || 'damage-popup';
    popup.innerText = text;
    popup.style.color = color;
    container.appendChild(popup);
    setTimeout(() => popup.remove(), 1000);
}

// 消えたブロックの位置から粒を飛び散らせる
function spawnParticles(targetEl, color, count = 6, spread = 60) {
    const layer = document.getElementById('fx-layer');
    if (!layer) return;
    const layerRect = layer.getBoundingClientRect();
    const rect = targetEl.getBoundingClientRect();
    const x = rect.left + rect.width / 2 - layerRect.left;
    const y = rect.top + rect.height / 2 - layerRect.top;
    for (let i = 0; i < count; i++) {
        const p = document.createElement('div');
        p.className = 'particle';
        const angle = Math.random() * Math.PI * 2;
        const dist = spread * (0.5 + Math.random() * 0.7);
        p.style.left = x + 'px';
        p.style.top = y + 'px';
        p.style.background = color;
        p.style.setProperty('--dx', `${Math.cos(angle) * dist}px`);
        p.style.setProperty('--dy', `${Math.sin(angle) * dist}px`);
        p.style.setProperty('--rot', `${Math.floor(Math.random() * 360)}deg`);
        layer.appendChild(p);
        setTimeout(() => p.remove(), 650);
    }
}

// コンボ数を画面中央に大きく表示。続くほど大きく、4コンボ以上で画面が揺れる
function showBigCombo(count) {
    const layer = document.getElementById('fx-layer');
    if (!layer) return;
    layer.querySelectorAll('.big-combo').forEach(el => el.remove());
    const el = document.createElement('div');
    el.className = 'big-combo';
    el.innerText = `${count} COMBO!`;
    el.style.fontSize = `${Math.min(28 + count * 8, 72)}px`;
    if (count >= 4) el.style.color = '#f97316';
    layer.appendChild(el);
    setTimeout(() => el.remove(), 700);
    if (count >= 4) shakeScreen(true);
}

function shakeScreen(strong = false) {
    const screen = document.getElementById('game-screen');
    if (!screen) return;
    screen.classList.remove('anim-shake-light', 'anim-shake-strong');
    void screen.offsetWidth;
    screen.classList.add(strong ? 'anim-shake-strong' : 'anim-shake-light');
}

function playEnemyDefeatAnimation() {
    const enemyImg = document.getElementById('enemy-img');
    if (enemyImg) {
        enemyImg.style.animation = '';
        enemyImg.classList.remove('anim-enemy-hit');
        void enemyImg.offsetWidth;
        enemyImg.classList.add('anim-enemy-defeat');
        spawnParticles(enemyImg, '#fde047', 24, 120);
    }
    document.getElementById('enemy-img-wrap')?.classList.remove('charging');
    document.getElementById('enemy-attack-badge')?.classList.remove('danger');
    document.getElementById('enemy-warning').innerText = '';
    shakeScreen(true);
    playEnemyDefeatSound();
    say('enemy', ENEMY_LINES[stages[currentStageIndex].name].defeat, 1500);
}

function playPlayerAttackAnimation(damage, isWeak = false) {
    const playerImg = document.getElementById('player-img');
    if (playerImg) {
        playerImg.classList.remove('anim-attack');
        void playerImg.offsetWidth;
        playerImg.classList.add('anim-attack');
    }
    setTimeout(() => playEnemyDamageAnimation(damage, false, isWeak), 150);
}

function playScreenEffect(type, text = '') {
    const container = document.getElementById('screen-effect-container');
    if (!container) return;
    const effect = document.createElement('div');
    effect.className = `screen-effect ${type}`;
    if (text) effect.innerText = text;
    container.appendChild(effect);
    setTimeout(() => effect.remove(), 1000);
}

function showSlashEffect(containerId) {
    const container = document.getElementById(containerId);
    if (!container) return;
    const slash = document.createElement('div');
    slash.className = 'slash-effect';
    container.appendChild(slash);
    setTimeout(() => slash.remove(), 300);
}

function playEnemyDamageAnimation(damage, isPoison, isWeak = false) {
    const enemyImg = document.getElementById('enemy-img');
    // 倒れる演出中は上書きしない
    if (enemyImg && !enemyImg.classList.contains('anim-enemy-defeat')) {
        enemyImg.classList.remove('anim-damage', 'anim-enemy-hit');
        void enemyImg.offsetWidth;
        enemyImg.classList.add(isPoison ? 'anim-damage' : 'anim-enemy-hit');
    }
    if (isPoison) {
        showPopup('enemy-container', `-${damage}`, '#a855f7');
        return;
    }
    showSlashEffect('enemy-container');
    playDamageSound();
    if (isWeak) {
        showPopup('enemy-container', 'WEAK!', '#fde047', 'popup-center weak-label');
        showPopup('enemy-container', `-${damage}`, '#fde047', 'popup-center damage-weak');
        playWeakSound();
        shakeScreen(true);
        // 毎回だとうるさいので、ときどきだけ言う
        if (Math.random() < 0.4) {
            const lines = PLAYER_LINES.weak;
            say('player', lines[Math.floor(Math.random() * lines.length)], 1000);
        }
    } else {
        showPopup('enemy-container', `-${damage}`, '#ff3333', 'popup-center damage-big');
        shakeScreen(false);
    }
}

function playEnemyAttackAnimation(damage) {
    const enemyImg = document.getElementById('enemy-img');
    const playerImg = document.getElementById('player-img');
    
    playScreenEffect('ef-enemy-attack');
    
    if (enemyImg) {
        enemyImg.style.animation = 'none';
        void enemyImg.offsetWidth;
        enemyImg.style.animation = 'attack 0.3s ease-in-out reverse';
        // インラインの animation が残ると、あとの被ダメージ演出が再生されなくなるため戻す
        setTimeout(() => { enemyImg.style.animation = ''; }, 350);
    }

    setTimeout(() => {
        if (playerImg) {
            playerImg.classList.remove('anim-damage');
            void playerImg.offsetWidth;
            playerImg.classList.add('anim-damage');
        }
        showSlashEffect('player-container');
        playDamageSound();
        showPopup('player-container', `-${damage}`, '#ff3333', 'popup-center damage-big');
        shakeScreen(true);
    }, 150);
}
