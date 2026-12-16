(() => {
  'use strict';

  const ART = 'Assets/Resources/Art/';
  const canvas = document.getElementById('gameCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });
  const shell = document.getElementById('gameShell');
  const menuScreen = document.getElementById('menuScreen');
  const gameOverScreen = document.getElementById('gameOverScreen');
  const scoreValue = document.getElementById('scoreValue');
  const bestValue = document.getElementById('bestValue');
  const livesValue = document.getElementById('livesValue');
  const finalScore = document.getElementById('finalScore');
  const finalBest = document.getElementById('finalBest');
  const statePill = document.getElementById('statePill');
  const stateText = document.getElementById('stateText');
  const toggleLabel = document.getElementById('toggleLabel');
  const feedback = document.getElementById('feedback');
  const toast = document.getElementById('toast');
  const soundButton = document.getElementById('soundButton');
  const toggleButton = document.getElementById('toggleButton');

  const images = {
    background: loadImage('night-garden-background.jpg'),
    lantern: loadImage('lantern-character.png'),
    firefly: loadImage('firefly.png'),
    rain: loadImage('raindrop-hazard.png')
  };

  const STORAGE_KEYS = { best: 'nightLanternBest_v1', sound: 'nightLanternSound_v1' };
  const W = 420;
  const MAX_LIVES = 3;
  const ambient = Array.from({ length: 34 }, () => ({
    x: Math.random() * W,
    y: Math.random() * 1100,
    r: 0.5 + Math.random() * 1.5,
    phase: Math.random() * Math.PI * 2,
    speed: 4 + Math.random() * 11
  }));

  let state = 'menu';
  let score = 0;
  let best = readNumber(STORAGE_KEYS.best, 0);
  let lives = MAX_LIVES;
  let lanternOpen = false;
  let soundEnabled = readBoolean(STORAGE_KEYS.sound, true);
  let objects = [];
  let particles = [];
  let spawnTimer = 0;
  let elapsed = 0;
  let lastTime = 0;
  let flash = 0;
  let lastType = '';
  let typeRun = 0;
  let toastTimer = 0;
  let feedbackTimer = 0;
  let audioContext = null;
  let cssWidth = 420;
  let cssHeight = 860;
  let scale = 1;
  let worldHeight = 860;
  let dpr = 1;

  function loadImage(name) {
    const image = new Image();
    image.src = ART + name;
    return image;
  }

  function readNumber(key, fallback) {
    try {
      const value = Number(window.localStorage.getItem(key));
      return Number.isFinite(value) && value >= 0 ? value : fallback;
    } catch (_) { return fallback; }
  }

  function readBoolean(key, fallback) {
    try {
      const value = window.localStorage.getItem(key);
      return value === null ? fallback : value === 'true';
    } catch (_) { return fallback; }
  }

  function save(key, value) {
    try { window.localStorage.setItem(key, String(value)); } catch (_) { /* Private browsing can disable storage. */ }
  }

  function resize() {
    const rect = canvas.getBoundingClientRect();
    cssWidth = Math.max(1, rect.width);
    cssHeight = Math.max(1, rect.height);
    scale = cssWidth / W;
    worldHeight = cssHeight / scale;
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.round(cssWidth * dpr);
    canvas.height = Math.round(cssHeight * dpr);
    ctx.setTransform(dpr * scale, 0, 0, dpr * scale, 0, 0);
  }

  function geometry() {
    const compact = worldHeight < 560;
    const spawnY = compact ? Math.max(70, worldHeight * 0.16) : Math.max(190, worldHeight * 0.26);
    const targetY = compact
      ? Math.min(worldHeight - 56, Math.max(spawnY + 88, worldHeight * 0.63))
      : worldHeight - 270;
    const lampY = compact ? worldHeight * 0.79 : worldHeight - 177;
    const distance = Math.max(100, targetY - spawnY);
    return { compact, spawnY, targetY, lampY, distance, laneX: W * 0.5 };
  }

  function updateHud() {
    scoreValue.textContent = String(score);
    bestValue.textContent = String(best);
    finalScore.textContent = String(score);
    finalBest.textContent = String(best);
    livesValue.replaceChildren();
    for (let index = 0; index < MAX_LIVES; index += 1) {
      const heart = document.createElement('span');
      heart.className = `life-icon${index >= lives ? ' lost' : ''}`;
      heart.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M12 21s-8.1-4.8-9.7-10.2C.8 5.8 4 2.7 7.5 3.1c1.9.2 3.4 1.3 4.5 3 1.1-1.7 2.6-2.8 4.5-3 3.5-.4 6.7 2.7 5.2 7.7C20.1 16.2 12 21 12 21Z"/></svg>';
      livesValue.appendChild(heart);
    }
  }

  function setLanternState(open) {
    lanternOpen = Boolean(open);
    statePill.classList.toggle('is-open', lanternOpen);
    stateText.textContent = lanternOpen ? 'Фонарь открыт' : 'Фонарь закрыт';
    toggleLabel.textContent = lanternOpen ? 'ЗАКРЫТЬ ФОНАРЬ' : 'ОТКРЫТЬ ФОНАРЬ';
  }

  function updateSoundButton() {
    soundButton.classList.toggle('is-muted', !soundEnabled);
    soundButton.setAttribute('aria-label', soundEnabled ? 'Выключить звук' : 'Включить звук');
    soundButton.title = soundEnabled ? 'Звук: включён' : 'Звук: выключен';
  }

  function updateScreens() {
    const inMenu = state === 'menu';
    const isOver = state === 'over';
    shell.classList.toggle('is-menu', inMenu);
    shell.classList.toggle('is-over', isOver);
    menuScreen.classList.toggle('is-hidden', !inMenu);
    gameOverScreen.classList.toggle('is-hidden', !isOver);
    gameOverScreen.setAttribute('aria-hidden', String(!isOver));
    if (inMenu) menuScreen.setAttribute('aria-hidden', 'false');
    else menuScreen.setAttribute('aria-hidden', 'true');
    updateHud();
  }

  function toggleLantern() {
    if (state !== 'playing') return;
    setLanternState(!lanternOpen);
    playTone(420, 0.055, 'sine', 0.035);
  }

  function startGame() {
    score = 0;
    lives = MAX_LIVES;
    objects = [];
    particles = [];
    spawnTimer = 0.65;
    elapsed = 0;
    lastType = '';
    typeRun = 0;
    flash = 0;
    setLanternState(false);
    state = 'playing';
    updateScreens();
    playTone(560, 0.09, 'sine', 0.045);
  }

  function returnToMenu() {
    state = 'menu';
    objects = [];
    particles = [];
    updateScreens();
  }

  function endGame() {
    state = 'over';
    objects = [];
    updateScreens();
    playTone(175, 0.22, 'triangle', 0.07);
  }

  function spawnObject() {
    const g = geometry();
    let kind = Math.random() < 0.64 ? 'firefly' : 'rain';
    if (typeRun >= 2 && kind === lastType) kind = lastType === 'firefly' ? 'rain' : 'firefly';
    typeRun = kind === lastType ? typeRun + 1 : 1;
    lastType = kind;

    const baseSpeed = Math.max(65, g.distance / 2.65);
    const speed = baseSpeed + Math.min(score, 55) * 1.35;
    objects.push({
      kind,
      x: g.laneX + (Math.random() - 0.5) * 22,
      y: g.spawnY,
      speed,
      phase: Math.random() * Math.PI * 2,
      rotation: (Math.random() - 0.5) * 0.12,
      resolved: false
    });
  }

  function handleObject(object) {
    if (object.resolved || state !== 'playing') return;
    object.resolved = true;
    const wantedOpen = object.kind === 'firefly';
    const correct = lanternOpen === wantedOpen;
    const g = geometry();

    if (correct) {
      score += 1;
      const newRecord = score > best;
      if (newRecord) {
        best = score;
        save(STORAGE_KEYS.best, best);
      }
      updateHud();
      emitParticles(g.laneX, g.targetY, object.kind === 'firefly' ? '#ffd36d' : '#91e8f3', 13);
      showFeedback(object.kind === 'firefly' ? 'ПОЙМАНО!' : 'КАПЛЯ ОТСКОЧИЛА', object.kind === 'rain');
      playTone(object.kind === 'firefly' ? 760 : 520, 0.095, 'sine', 0.045);
      if (newRecord && score > 2) showToast('НОВЫЙ РЕКОРД!');
    } else {
      lives -= 1;
      flash = 0.28;
      updateHud();
      emitParticles(g.laneX, g.targetY, '#ff9f90', 9);
      showFeedback(object.kind === 'firefly' ? 'СВЕТЛЯЧОК УЛЕТЕЛ' : 'КАПЛЯ ПОГАСИЛА ОГОНЁК', false, true);
      playTone(205, 0.16, 'triangle', 0.06);
      if (lives <= 0) endGame();
    }
  }

  function emitParticles(x, y, color, count) {
    for (let i = 0; i < count; i += 1) {
      const angle = (Math.PI * 2 * i) / count + Math.random() * 0.35;
      const velocity = 28 + Math.random() * 95;
      const life = 0.35 + Math.random() * 0.5;
      particles.push({ x, y, vx: Math.cos(angle) * velocity, vy: Math.sin(angle) * velocity - 25, life, maxLife: life, size: 1.5 + Math.random() * 3, color });
    }
  }

  function showFeedback(text, blue = false, bad = false) {
    feedback.textContent = text;
    feedback.classList.toggle('is-blue', blue);
    feedback.classList.toggle('is-bad', bad);
    feedback.classList.add('show');
    window.clearTimeout(feedbackTimer);
    feedbackTimer = window.setTimeout(() => feedback.classList.remove('show'), 620);
  }

  function showToast(text) {
    toast.textContent = text;
    toast.classList.add('show');
    window.clearTimeout(toastTimer);
    toastTimer = window.setTimeout(() => toast.classList.remove('show'), 1200);
  }

  function unlockAudio() {
    if (!soundEnabled) return null;
    const AudioContextClass = window.AudioContext || window.webkitAudioContext;
    if (!AudioContextClass) return null;
    if (!audioContext) audioContext = new AudioContextClass();
    if (audioContext.state === 'suspended') audioContext.resume().catch(() => {});
    return audioContext;
  }

  function playTone(frequency, duration, type, volume) {
    if (!soundEnabled) return;
    const ac = unlockAudio();
    if (!ac) return;
    const oscillator = ac.createOscillator();
    const gain = ac.createGain();
    oscillator.type = type;
    oscillator.frequency.setValueAtTime(frequency, ac.currentTime);
    gain.gain.setValueAtTime(0.0001, ac.currentTime);
    gain.gain.exponentialRampToValueAtTime(volume, ac.currentTime + 0.012);
    gain.gain.exponentialRampToValueAtTime(0.0001, ac.currentTime + duration);
    oscillator.connect(gain);
    gain.connect(ac.destination);
    oscillator.start();
    oscillator.stop(ac.currentTime + duration + 0.02);
  }

  function toggleSound() {
    soundEnabled = !soundEnabled;
    save(STORAGE_KEYS.sound, soundEnabled);
    updateSoundButton();
    if (soundEnabled) playTone(610, 0.07, 'sine', 0.04);
  }

  function drawBackground() {
    const image = images.background;
    if (image.complete && image.naturalWidth > 0) {
      const factor = Math.max(W / image.naturalWidth, worldHeight / image.naturalHeight);
      const drawWidth = image.naturalWidth * factor;
      const drawHeight = image.naturalHeight * factor;
      ctx.drawImage(image, (W - drawWidth) * 0.5, (worldHeight - drawHeight) * 0.5, drawWidth, drawHeight);
    } else {
      const gradient = ctx.createLinearGradient(0, 0, 0, worldHeight);
      gradient.addColorStop(0, '#121b43');
      gradient.addColorStop(1, '#102b40');
      ctx.fillStyle = gradient;
      ctx.fillRect(0, 0, W, worldHeight);
    }
    const shade = ctx.createLinearGradient(0, 0, 0, worldHeight);
    shade.addColorStop(0, 'rgba(7, 12, 31, .22)');
    shade.addColorStop(0.48, 'rgba(7, 14, 34, .04)');
    shade.addColorStop(1, 'rgba(6, 19, 34, .35)');
    ctx.fillStyle = shade;
    ctx.fillRect(0, 0, W, worldHeight);
  }

  function drawAmbient(dt) {
    for (const mote of ambient) {
      const y = (mote.y + elapsed * mote.speed) % worldHeight;
      const pulse = 0.28 + (Math.sin(elapsed * 1.5 + mote.phase) + 1) * 0.19;
      ctx.beginPath();
      ctx.arc(mote.x, y, mote.r, 0, Math.PI * 2);
      ctx.fillStyle = `rgba(255, 226, 160, ${pulse})`;
      ctx.fill();
    }
  }

  function drawLane() {
    const g = geometry();
    const top = g.spawnY + 30;
    ctx.save();
    ctx.setLineDash([2, 13]);
    ctx.lineWidth = 1.5;
    ctx.strokeStyle = lanternOpen ? 'rgba(255, 214, 132, .18)' : 'rgba(187, 221, 244, .16)';
    ctx.beginPath();
    ctx.moveTo(g.laneX, top);
    ctx.lineTo(g.laneX, g.targetY - 12);
    ctx.stroke();
    ctx.restore();

    const pulse = 1 + Math.sin(elapsed * 2.7) * 0.045;
    ctx.save();
    ctx.translate(g.laneX, g.targetY);
    ctx.scale(pulse, pulse);
    ctx.shadowColor = lanternOpen ? 'rgba(255, 204, 92, .48)' : 'rgba(134, 220, 238, .33)';
    ctx.shadowBlur = 16;
    ctx.strokeStyle = lanternOpen ? 'rgba(255, 221, 146, .72)' : 'rgba(157, 230, 244, .58)';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.ellipse(0, 0, 47, 12, 0, 0, Math.PI * 2);
    ctx.stroke();
    ctx.shadowBlur = 0;
    ctx.fillStyle = 'rgba(11, 28, 55, .26)';
    ctx.beginPath();
    ctx.ellipse(0, 0, 38, 7, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  function drawLamp() {
    const g = geometry();
    const size = g.compact ? 88 : 154;
    const x = W * 0.5;
    const y = g.lampY;
    const glowRadius = g.compact ? 74 : 122;
    const glow = ctx.createRadialGradient(x, y + 4, 4, x, y + 4, glowRadius);
    if (lanternOpen) {
      glow.addColorStop(0, 'rgba(255, 194, 75, .42)');
      glow.addColorStop(0.4, 'rgba(255, 178, 64, .18)');
      glow.addColorStop(1, 'rgba(255, 178, 64, 0)');
    } else {
      glow.addColorStop(0, 'rgba(255, 205, 115, .17)');
      glow.addColorStop(1, 'rgba(255, 178, 64, 0)');
    }
    ctx.fillStyle = glow;
    ctx.fillRect(x - glowRadius, y - glowRadius, glowRadius * 2, glowRadius * 2);

    const lamp = images.lantern;
    if (lamp.complete && lamp.naturalWidth > 0) {
      ctx.save();
      ctx.shadowColor = lanternOpen ? 'rgba(255, 194, 75, .72)' : 'rgba(255, 186, 79, .25)';
      ctx.shadowBlur = lanternOpen ? 24 : 8;
      ctx.drawImage(lamp, x - size * 0.5, y - size * 0.5, size, size);
      ctx.restore();
    } else {
      ctx.save();
      ctx.fillStyle = '#b78342';
      ctx.strokeStyle = '#f8ce79';
      ctx.lineWidth = 3;
      ctx.fillRect(x - 48, y - 52, 96, 104);
      ctx.strokeRect(x - 48, y - 52, 96, 104);
      ctx.fillStyle = lanternOpen ? '#ffe49b' : '#a76932';
      ctx.fillRect(x - 34, y - 31, 68, 62);
      ctx.restore();
    }
  }

  function drawObjects(dt) {
    const g = geometry();
    for (const object of objects) {
      object.phase += dt * (object.kind === 'firefly' ? 3 : 1.5);
      object.y += object.speed * dt;
      const bob = Math.sin(object.phase) * 4;
      const image = object.kind === 'firefly' ? images.firefly : images.rain;
      const size = object.kind === 'firefly' ? (g.compact ? 47 : 65) : (g.compact ? 42 : 58);
      ctx.save();
      ctx.translate(object.x + bob, object.y);
      ctx.rotate(object.kind === 'rain' ? object.rotation + Math.sin(object.phase) * 0.04 : Math.sin(object.phase) * 0.05);
      ctx.shadowColor = object.kind === 'firefly' ? 'rgba(255, 199, 69, .82)' : 'rgba(91, 215, 236, .68)';
      ctx.shadowBlur = object.kind === 'firefly' ? 20 : 14;
      if (image.complete && image.naturalWidth > 0) {
        const aspect = image.naturalWidth / image.naturalHeight;
        const width = size * aspect;
        ctx.drawImage(image, -width * 0.5, -size * 0.5, width, size);
      } else {
        ctx.fillStyle = object.kind === 'firefly' ? '#ffd36a' : '#84e2ef';
        ctx.beginPath();
        if (object.kind === 'firefly') ctx.arc(0, 0, size * .34, 0, Math.PI * 2);
        else { ctx.moveTo(0, -size * .42); ctx.quadraticCurveTo(size * .48, size * .12, 0, size * .42); ctx.quadraticCurveTo(-size * .48, size * .12, 0, -size * .42); }
        ctx.fill();
      }
      ctx.restore();
    }
  }

  function drawParticles(dt) {
    const remaining = [];
    for (const particle of particles) {
      particle.life -= dt;
      if (particle.life <= 0) continue;
      particle.x += particle.vx * dt;
      particle.y += particle.vy * dt;
      particle.vy += 65 * dt;
      const alpha = Math.max(0, particle.life / particle.maxLife);
      ctx.globalAlpha = alpha;
      ctx.fillStyle = particle.color;
      ctx.shadowColor = particle.color;
      ctx.shadowBlur = 8;
      ctx.beginPath();
      ctx.arc(particle.x, particle.y, particle.size * alpha, 0, Math.PI * 2);
      ctx.fill();
      ctx.globalAlpha = 1;
      ctx.shadowBlur = 0;
      remaining.push(particle);
    }
    particles = remaining;
  }

  function render(dt) {
    ctx.setTransform(dpr * scale, 0, 0, dpr * scale, 0, 0);
    ctx.clearRect(0, 0, W, worldHeight);
    drawBackground();
    drawAmbient(dt);
    drawLane();
    drawObjects(dt);
    drawParticles(dt);
    drawLamp();
    if (flash > 0) {
      flash = Math.max(0, flash - dt);
      ctx.fillStyle = `rgba(255, 111, 103, ${Math.min(.18, flash * .5)})`;
      ctx.fillRect(0, 0, W, worldHeight);
    }
  }

  function frame(timestamp) {
    if (!lastTime) lastTime = timestamp;
    const dt = Math.min(0.035, Math.max(0, (timestamp - lastTime) / 1000));
    lastTime = timestamp;
    if (state === 'playing') {
      elapsed += dt;
      const g = geometry();
      spawnTimer -= dt;
      if (spawnTimer <= 0) {
        spawnObject();
        const tier = Math.floor(score / 9);
        spawnTimer = Math.max(0.72, 1.32 - tier * 0.105);
      }
      const remaining = [];
      for (const object of objects) {
        if (!object.resolved && object.y >= g.targetY) {
          handleObject(object);
        }
        if (!object.resolved && object.y < worldHeight + 90) remaining.push(object);
      }
      objects = remaining;
    } else {
      elapsed += dt * 0.25;
    }
    render(dt);
    requestAnimationFrame(frame);
  }

  function onCanvasPress(event) {
    if (state !== 'playing') return;
    event.preventDefault();
    toggleLantern();
  }

  function onKeyDown(event) {
    if (event.code === 'Space') {
      event.preventDefault();
      if (state === 'playing') toggleLantern();
      else if (state === 'menu') startGame();
      else if (state === 'over') startGame();
    } else if (event.code === 'Enter' && state === 'menu') {
      startGame();
    }
  }

  function bindEvents() {
    window.addEventListener('resize', resize, { passive: true });
    canvas.addEventListener('pointerdown', onCanvasPress, { passive: false });
    toggleButton.addEventListener('click', toggleLantern);
    document.getElementById('startButton').addEventListener('click', startGame);
    document.getElementById('restartButton').addEventListener('click', startGame);
    document.getElementById('menuButton').addEventListener('click', returnToMenu);
    soundButton.addEventListener('click', toggleSound);
    document.addEventListener('keydown', onKeyDown);
    document.addEventListener('visibilitychange', () => { lastTime = 0; });
    window.addEventListener('contextmenu', (event) => event.preventDefault());
  }

  resize();
  setLanternState(false);
  updateHud();
  updateSoundButton();
  updateScreens();
  bindEvents();
  requestAnimationFrame(frame);
})();
