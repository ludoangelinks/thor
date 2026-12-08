// Pont xterm.js <-> C# (protocole JSON, voir plan CONTRATS section 11).
(function () {
  'use strict';

  var DARK = {
    background: '#23272e', foreground: '#d4d4d4', cursor: '#d4d4d4', selectionBackground: '#264f78',
    black: '#3b3b3b', red: '#e06c75', green: '#98c379', yellow: '#e5c07b', blue: '#61afef', magenta: '#c678dd', cyan: '#56b6c2', white: '#d4d4d4',
    brightBlack: '#7f848e', brightRed: '#ff6b6b', brightGreen: '#a8e67a', brightYellow: '#ffd866', brightBlue: '#7cb8ff', brightMagenta: '#e599f7', brightCyan: '#7fdbca', brightWhite: '#ffffff'
  };
  var LIGHT = {
    background: '#f5f6f8', foreground: '#1e1e1e', cursor: '#1e1e1e', selectionBackground: '#add6ff',
    black: '#1e1e1e', red: '#c62828', green: '#2e7d32', yellow: '#a66f00', blue: '#1565c0', magenta: '#8e24aa', cyan: '#00838f', white: '#6b6b6b',
    brightBlack: '#757575', brightRed: '#d32f2f', brightGreen: '#2e7d32', brightYellow: '#b26a00', brightBlue: '#0d47a1', brightMagenta: '#7b1fa2', brightCyan: '#006064', brightWhite: '#1e1e1e'
  };
  // bleu nuit : mêmes couleurs ANSI que le sombre, fond marine
  var NIGHT = Object.assign({}, DARK, {
    background: '#0f1a2b', foreground: '#dbe4f0', cursor: '#7cb8ff', selectionBackground: '#1f3f6b', black: '#1a2a44', brightBlack: '#6b7d99'
  });
  var HOTKEYS = {
    'Ctrl+Tab': true, 'Ctrl+Shift+Tab': true, 'Ctrl+Shift+T': true,
    'Ctrl+Shift+W': true, 'Ctrl+Shift+K': true, 'Ctrl+Shift+F': true, 'Ctrl+Shift+E': true
  };

  var post = function (msg) {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage(JSON.stringify(msg));
    }
  };

  var state = { copyOnSelect: true, rightClickPaste: true, highlight: true, disconnected: false };
  var term = null, fit = null, search = null, webgl = null;
  var highlighter = window.TermHighlight ? window.TermHighlight.create() : null;

  function writeOutput(bytes) {
    if (state.highlight && highlighter) {
      var text;
      try { text = highlighter.process(bytes); } catch (e) { text = null; }
      if (text !== null) { term.write(text); return; }
    }
    term.write(bytes);
  }
  var resizeTimer = null;

  function applyTheme(name) {
    var theme = name === 'light' ? LIGHT : name === 'night' ? NIGHT : DARK;
    document.body.style.background = theme.background;
    if (term) { term.options.theme = theme; }
  }

  function sendResize() {
    if (!term) { return; }
    var el = document.getElementById('term');
    post({ type: 'resize', cols: term.cols, rows: term.rows, width: el.clientWidth, height: el.clientHeight });
  }

  function doFit() {
    if (!fit || !term) { return; }
    try { fit.fit(); } catch (e) { /* conteneur invisible */ }
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(sendResize, 100);
  }

  function enableWebgl() {
    try {
      webgl = new WebglAddon.WebglAddon();
      webgl.onContextLoss(function () {
        try { webgl.dispose(); } catch (e) { /* ignore */ }
        webgl = null;
      });
      term.loadAddon(webgl);
    } catch (e) {
      webgl = null; // repli sur le rendu DOM
    }
  }

  function comboOf(e) {
    var key = e.key;
    if (key === 'Control' || key === 'Shift' || key === 'Alt' || key === 'Meta') { return ''; }
    var parts = [];
    if (e.ctrlKey) { parts.push('Ctrl'); }
    if (e.shiftKey) { parts.push('Shift'); }
    if (e.altKey) { parts.push('Alt'); }
    parts.push(key.length === 1 ? key.toUpperCase() : key);
    return parts.join('+');
  }

  function bytesFromBase64(b64) {
    var bin = atob(b64);
    var arr = new Uint8Array(bin.length);
    for (var i = 0; i < bin.length; i++) { arr[i] = bin.charCodeAt(i); }
    return arr;
  }

  // dossier courant du shell pour le panneau fichiers : OSC 7 (file://hôte/chemin) ou chemin de l'invite sous le curseur
  var PROMPT_TAIL = /([A-Za-z_][\w.-]*)@[\w.-]+[: ]+([~\/][^$#>%\]]*?)\]?\s?[$#>%]\s?$/;
  var lastCwd = null, cwdTimer = null;

  function reportCwd(user, path) {
    var key = (user || '') + '|' + path;
    if (!path || key === lastCwd) { return; }
    lastCwd = key;
    post({ type: 'cwd', user: user || '', path: path });
  }

  function scanPrompt() {
    cwdTimer = null;
    var b = term.buffer.active;
    if (b.type !== 'normal') { return; }
    var line = b.getLine(b.baseY + b.cursorY);
    if (!line) { return; }
    var m = PROMPT_TAIL.exec(line.translateToString(true, 0, b.cursorX));
    if (m) { reportCwd(m[1], m[2]); }
  }

  function watchWorkingDirectory() {
    term.onWriteParsed(function () { if (!cwdTimer) { cwdTimer = setTimeout(scanPrompt, 150); } });
    term.parser.registerOscHandler(7, function (data) {
      var m = /^file:\/\/[^\/]*(\/.*)$/.exec(data);
      if (m) { try { reportCwd('', decodeURIComponent(m[1])); } catch (e) { /* URI invalide */ } }
      return true;
    });
  }

  function create(cfg) {
    var host = document.getElementById('term');
    term = new Terminal({
      allowProposedApi: true,
      scrollback: cfg.scrollback || 10000,
      fontFamily: cfg.fontFamily || 'Cascadia Mono, Consolas, monospace',
      fontSize: cfg.fontSize || 14,
      cursorBlink: true
    });
    fit = new FitAddon.FitAddon();
    search = new SearchAddon.SearchAddon();
    term.loadAddon(fit);
    term.loadAddon(search);
    term.loadAddon(new WebLinksAddon.WebLinksAddon(function (e, uri) { post({ type: 'openLink', uri: uri }); }));
    term.open(host);
    enableWebgl();
    applyTheme(cfg.theme);

    term.onData(function (data) {
      if (state.disconnected) {
        if (data === '\r') { post({ type: 'reconnect' }); }
        return;
      }
      post({ type: 'input', data: data });
    });
    term.onBinary(function (data) { if (!state.disconnected) { post({ type: 'binary', data: data }); } });
    term.onTitleChange(function (t) { post({ type: 'title', text: t }); });
    watchWorkingDirectory();
    term.onSelectionChange(function () {
      if (state.copyOnSelect && term.hasSelection()) { post({ type: 'copy', text: term.getSelection() }); }
    });
    if (search.onDidChangeResults) {
      search.onDidChangeResults(function (r) {
        post({ type: 'searchResults', index: r.resultIndex, count: r.resultCount });
      });
    }

    term.attachCustomKeyEventHandler(function (e) {
      if (e.type !== 'keydown') { return true; }
      var combo = comboOf(e);
      // preventDefault : sinon Chromium colle aussi lui-même (Ctrl+Maj+V = coller en texte brut) et le texte arrive deux fois
      if (combo === 'Ctrl+Shift+C') {
        e.preventDefault();
        if (term.hasSelection()) { post({ type: 'copy', text: term.getSelection() }); }
        return false;
      }
      // Ctrl+C copie seulement s'il y a une sélection ; sinon il part au serveur (^C, interruption)
      if (combo === 'Ctrl+C' && term.hasSelection()) {
        e.preventDefault();
        post({ type: 'copy', text: term.getSelection() });
        term.clearSelection();
        return false;
      }
      if (combo === 'Ctrl+Shift+V' || combo === 'Ctrl+V') { e.preventDefault(); post({ type: 'requestPaste' }); return false; }
      if (HOTKEYS[combo]) { e.preventDefault(); post({ type: 'hotkey', combo: combo }); return false; }
      return true;
    });

    host.addEventListener('contextmenu', function (e) {
      e.preventDefault();
      if (state.rightClickPaste) { post({ type: 'requestPaste' }); }
    });

    window.addEventListener('resize', doFit);
    if (window.ResizeObserver) { new ResizeObserver(doFit).observe(host); }
    try { fit.fit(); } catch (e) { /* ignore */ }
    post({ type: 'ready', cols: term.cols, rows: term.rows });
    term.focus();
  }

  function configure(msg) {
    state.copyOnSelect = !!msg.copyOnSelect;
    state.rightClickPaste = !!msg.rightClickPaste;
    state.highlight = msg.highlight !== false;
    if (!term) { create(msg); return; }
    if (msg.fontFamily) { term.options.fontFamily = msg.fontFamily; }
    if (msg.fontSize) { term.options.fontSize = msg.fontSize; }
    if (msg.scrollback) { term.options.scrollback = msg.scrollback; }
    applyTheme(msg.theme);
    doFit();
  }

  function runSearch(msg) {
    if (!search || !msg.query) { return; }
    var opts = {
      caseSensitive: !!msg.caseSensitive,
      regex: !!msg.regex,
      decorations: {
        matchOverviewRuler: '#d18616',
        activeMatchColorOverviewRuler: '#a05a00',
        matchBackground: '#515c6a',
        activeMatchBackground: '#ea5c00'
      }
    };
    if (msg.direction === 'previous') { search.findPrevious(msg.query, opts); } else { search.findNext(msg.query, opts); }
  }

  function onMessage(ev) {
    var msg;
    try { msg = typeof ev.data === 'string' ? JSON.parse(ev.data) : ev.data; } catch (e) { return; }
    if (!msg || !msg.type) { return; }
    switch (msg.type) {
      case 'init':
      case 'config': configure(msg); break;
      case 'output': if (term) { writeOutput(bytesFromBase64(msg.data)); } break;
      case 'paste': if (term) { term.paste(msg.text || ''); } break;
      case 'search': runSearch(msg); break;
      case 'searchClear': if (search) { search.clearDecorations(); } break;
      case 'focus': if (term) { term.focus(); } break;
      case 'clear': if (term) { term.reset(); } if (highlighter) { highlighter.reset(); } break;
      case 'status':
        var wasDisconnected = state.disconnected;
        state.disconnected = msg.state === 'disconnected';
        if (term && state.disconnected && !wasDisconnected) {
          term.write('\r\n\u001b[33m[Déconnecté — Entrée pour reconnecter]\u001b[0m\r\n');
        }
        break;
    }
  }

  window.chrome.webview.addEventListener('message', onMessage);
})();
