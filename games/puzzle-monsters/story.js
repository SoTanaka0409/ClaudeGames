// 物語（プロローグ・エンディング・セリフ）と、ムービー風シーン（カットシーン）の再生

// 名前を変えたいときはここだけ直せばよい
const HERO_NAME = "カイ";
const HEROINE_NAME = "ミナ";

// ステージごとの場所の名前
const STAGE_PLACES = ["森の入口", "古の遺跡", "竜の巣"];

// --- カットシーンの台本 ---
// bg: 背景 / visual: 表示する絵（下の CUTSCENE_VISUALS） / lines: 1行ずつ表示する文
const PROLOGUE = [
    {
        bg: "cs-dusk",
        visual: ["village", "scarf"],
        lines: [
            "小さな村の、いつもの夕暮れ。",
            `${HEROINE_NAME}「はい、これ。お守りだよ」`,
            `${HEROINE_NAME}「${HERO_NAME}が、どこへ行っても無事に帰ってこられるように」`
        ]
    },
    {
        bg: "cs-night",
        visual: ["village", "dragon-pass"],
        lines: [
            "その夜――",
            "黒い翼が、村の空を覆った。",
            `翌朝、${HEROINE_NAME}の姿はどこにもなかった。`
        ]
    },
    {
        bg: "cs-dawn",
        visual: ["hero"],
        lines: [
            "残されたのは、赤いスカーフだけ。",
            `${HERO_NAME}「待ってろ、${HEROINE_NAME}」`,
            `${HERO_NAME}「必ず、連れて帰る！」`
        ]
    }
];

const ENDING = [
    {
        bg: "cs-cave",
        visual: ["glow"],
        lines: [
            "竜の巣の、いちばん奥。",
            `かすかな光の中に、${HEROINE_NAME}がいた。`
        ]
    },
    {
        bg: "cs-dawn",
        visual: ["hero"],
        lines: [
            `${HEROINE_NAME}「${HERO_NAME}…！ そのスカーフ…」`,
            `${HERO_NAME}「言っただろ。必ず帰るって」`,
            "ふたりは、朝日の中を村へ帰っていった。"
        ]
    }
];

const GAMEOVER_SCENES = [
    {
        bg: "cs-night",
        visual: ["scarf-fly"],
        lines: [
            `${HERO_NAME}「${HEROINE_NAME}……ごめん……」`
        ]
    }
];

// --- 戦闘中のセリフ ---
const ENEMY_LINES = {
    "スライム": {
        intro: "ぷるる…ここは通さないぷる！",
        charge: "ぷるぷる…力がたまってきたぷる…！",
        attack: "ぷるーん！",
        defeat: "ぷ、ぷるぅ…"
    },
    "ゴーレム": {
        intro: "…シンニュウシャ…ハイジョスル…",
        charge: "…エネルギー…ジュウテン…",
        attack: "…ハイジョ…！",
        defeat: "…キノウ…テイシ…"
    },
    "ドラゴン": {
        intro: "小僧…あの娘を取り返しに来たか",
        charge: "グルルル…燃え尽きるがいい…！",
        attack: "ガアアアッ！",
        defeat: "見事だ…小さき剣士よ…"
    }
};

const PLAYER_LINES = {
    stageStart: [`待ってろ、${HEROINE_NAME}！`, "こんなところで止まれない！", `${HEROINE_NAME}を返してもらう！`],
    weak: ["そこだっ！", "効いてる！", "いける！"],
    skill1: "くらえ、クロス斬り！",
    skill2: "まだ戦える…！",
    skill3: "流れを変える！",
    pinch: "まだ…倒れるわけには…！"
};

// --- カットシーンの絵 ---
const SCARF_SVG = `
<svg viewBox="0 0 120 120" class="scarf-svg">
    <path d="M18 38 Q60 18 102 38 Q92 56 60 56 Q28 56 18 38Z" fill="#dc2626" stroke="#7f1d1d" stroke-width="3"/>
    <path class="scarf-tail" d="M66 52 Q78 80 70 112 L86 110 Q94 78 82 50Z" fill="#b91c1c" stroke="#7f1d1d" stroke-width="3"/>
</svg>`;

const CUTSCENE_VISUALS = {
    // 家並みのシルエット。窓の明かりは dragon-pass で消える
    village(stage) {
        const div = document.createElement('div');
        div.className = 'cs-village';
        div.innerHTML = `
<svg viewBox="0 0 400 110" preserveAspectRatio="xMidYMax meet">
    <polygon points="10,110 10,60 45,30 80,60 80,110" fill="#1e1b2e"/>
    <polygon points="95,110 95,70 125,45 155,70 155,110" fill="#1e1b2e"/>
    <polygon points="170,110 170,50 215,15 260,50 260,110" fill="#1e1b2e"/>
    <polygon points="275,110 275,65 310,38 345,65 345,110" fill="#1e1b2e"/>
    <rect x="355" y="75" width="40" height="35" fill="#1e1b2e"/>
    <rect class="cs-window" x="35" y="70" width="14" height="14"/>
    <rect class="cs-window" x="118" y="80" width="12" height="12"/>
    <rect class="cs-window" x="195" y="62" width="14" height="14"/>
    <rect class="cs-window" x="222" y="62" width="14" height="14"/>
    <rect class="cs-window" x="303" y="78" width="12" height="12"/>
    <rect x="0" y="105" width="400" height="5" fill="#1e1b2e"/>
</svg>`;
        stage.appendChild(div);
    },
    scarf(stage) {
        const div = document.createElement('div');
        div.className = 'cs-scarf';
        div.innerHTML = SCARF_SVG;
        stage.appendChild(div);
    },
    // ドラゴンの影が空を横切り、村の明かりが消える
    "dragon-pass"(stage) {
        const img = document.createElement('img');
        img.src = getSprite('enemy.png');
        img.className = 'cs-dragon';
        stage.appendChild(img);
        setTimeout(() => {
            stage.querySelector('.cs-village')?.classList.add('lights-out');
            const cs = document.getElementById('cutscene');
            cs.classList.remove('anim-shake-strong');
            void cs.offsetWidth;
            cs.classList.add('anim-shake-strong');
            playDamageSound();
        }, 1300);
    },
    hero(stage) {
        const div = document.createElement('div');
        div.className = 'cs-hero';
        div.innerHTML = `<img src="${getSprite('player.png')}" alt="${HERO_NAME}"><div class="cs-hero-scarf">${SCARF_SVG}</div>`;
        stage.appendChild(div);
    },
    "scarf-fly"(stage) {
        const div = document.createElement('div');
        div.className = 'cs-scarf cs-scarf-fly';
        div.innerHTML = SCARF_SVG;
        stage.appendChild(div);
    },
    glow(stage) {
        const div = document.createElement('div');
        div.className = 'cs-glow';
        stage.appendChild(div);
    }
};

// --- カットシーンの再生 ---
let cutsceneState = null;

function playCutscene(scenes, onDone) {
    cutsceneState = { scenes, sceneIndex: 0, lineIndex: 0, timer: null, fullText: '', onDone };
    showCutsceneScene();
}

function showCutsceneScene() {
    const st = cutsceneState;
    const scene = st.scenes[st.sceneIndex];
    const el = document.getElementById('cutscene');
    el.className = `cutscene ${scene.bg}`;
    const stage = document.getElementById('cutscene-stage');
    stage.innerHTML = '';
    (scene.visual || []).forEach(v => CUTSCENE_VISUALS[v] && CUTSCENE_VISUALS[v](stage));
    st.lineIndex = 0;
    typeCutsceneLine();
}

// 文字を1文字ずつ表示する
function typeCutsceneLine() {
    const st = cutsceneState;
    const textEl = document.getElementById('cutscene-text');
    st.fullText = st.scenes[st.sceneIndex].lines[st.lineIndex];
    let i = 0;
    textEl.innerText = '';
    clearInterval(st.timer);
    st.timer = setInterval(() => {
        i++;
        textEl.innerText = st.fullText.slice(0, i);
        if (i % 2 === 0) playTone(880, 'square', 0.02, 0.02);
        if (i >= st.fullText.length) {
            clearInterval(st.timer);
            st.timer = null;
        }
    }, 45);
}

function advanceCutscene() {
    const st = cutsceneState;
    if (!st) return;
    // 表示途中なら、まず全文を出す
    if (st.timer) {
        clearInterval(st.timer);
        st.timer = null;
        document.getElementById('cutscene-text').innerText = st.fullText;
        return;
    }
    st.lineIndex++;
    if (st.lineIndex < st.scenes[st.sceneIndex].lines.length) {
        typeCutsceneLine();
        return;
    }
    st.sceneIndex++;
    if (st.sceneIndex < st.scenes.length) {
        showCutsceneScene();
    } else {
        endCutscene();
    }
}

function endCutscene() {
    const st = cutsceneState;
    if (!st) return;
    clearInterval(st.timer);
    cutsceneState = null;
    document.getElementById('cutscene').className = 'cutscene hidden';
    if (st.onDone) st.onDone();
}

function skipCutscene(event) {
    event.stopPropagation();
    endCutscene();
}

document.addEventListener('keydown', e => {
    if (cutsceneState && (e.key === 'Enter' || e.key === ' ')) {
        e.preventDefault();
        advanceCutscene();
    }
});
