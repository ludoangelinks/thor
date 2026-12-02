// Coloration syntaxique côté client (esprit MobaXterm) : invite, commande saisie, mots-clés, IP.
// Ne touche jamais au texte déjà coloré par le serveur ni à l'écran alterné (vim, htop, less…).
(function () {
  'use strict';

  var RESET = '\u001b[0m';
  var COLORS = {
    user: '1;92', root: '1;91', path: '1;94', sigil: '1;97',
    command: '1;93',
    error: '1;91', warn: '1;38;5;208', ok: '1;92', off: '95',
    ip: '96', mac: '36', date: '35', url: '4;94'
  };

  // invite en fin de ligne : user@hôte:chemin$  |  [user@hôte chemin]#  |  user@hôte ~ %
  // un chemin absolu ou ~ peut contenir des espaces (/mnt/c/Users/x/OneDrive - Société/…)
  var PROMPT = /^(.*?)(\[?)([A-Za-z_][\w.-]*)@([\w.-]+)([: ]+)((?:[~\/][^$#>%\]]*?)|[^\s$#>%\]]*)(\]?\s?)([$#>%])(\s?)$/;
  // invite réaffichée en début de ligne par readline (historique, édition), suivie de la commande
  var PROMPT_HEAD = /^\[?[A-Za-z_][\w.-]*@[\w.-]+[: ]+(?:[~\/][^$#>%\]]*?|[^\s$#>%\]]*)\]?\s?[$#>%]\s?/;
  var CURSOR_MOVES = 'ABCDEFGHIZadefs`u';

  var RULES = [
    ['url', /\bhttps?:\/\/[^\s'"<>]+/],
    ['ip', /\b(?:25[0-5]|2[0-4]\d|1?\d?\d)(?:\.(?:25[0-5]|2[0-4]\d|1?\d?\d)){3}(?:\/\d{1,2}|:\d{1,5})?\b/],
    ['mac', /\b[0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){5}\b/],
    ['date', /\b\d{4}-\d{2}-\d{2}(?:[T ]\d{2}:\d{2}(?::\d{2})?)?\b|\b\d{2}:\d{2}:\d{2}\b/],
    ['error', /\b(?:errors?|fail(?:ed|ure|s)?|fatal|denied|refused|critical|crit|panic|emerg|abort(?:ed)?|exception|unreachable|timed out|timeout|invalid|incorrect|not found|no such file or directory|permission denied|cannot|can't|segfault|erreurs?|échec|échoué|refusée?|introuvable|impossible)\b/i],
    ['warn', /\b(?:warn(?:ing|ings)?|deprecated|attention|avertissement|degraded|retry(?:ing)?)\b/i],
    ['ok', /\b(?:ok|success(?:ful(?:ly)?)?|succeeded|done|passed|active|running|enabled|started|up|connected|listening|established|accepted|healthy|online|réussie?|actif|démarré)\b/i],
    ['off', /\b(?:inactive|disabled|stopped|down|dead|closed|offline|exited|failed-over|arrêté|désactivé)\b/i]
  ];
  var CASE_ONLY = { up: true, down: true, ok: true };
  var COMBINED =new RegExp(RULES.map(function (r) { return '(' + r[1].source + ')'; }).join('|'), 'gi');

  function wrap(code, text) { return '\u001b[' + code + 'm' + text + RESET; }

  function highlightKeywords(text) {
    return text.replace(COMBINED, function (m) {
      for (var i = 1; i < arguments.length - 2; i++) {
        if (arguments[i] !== undefined) {
          var name = RULES[i - 1][0];
          // « up », « down », « ok » seulement en majuscules (ip link, OK) : évite « setting up », « shut down »
          if (CASE_ONLY[m.toLowerCase()] && m !== m.toUpperCase()) { return m; }
          return wrap(COLORS[name], m);
        }
      }
      return m;
    });
  }

  function highlightPrompt(text) {
    var p = PROMPT.exec(text);
    if (!p) { return null; }
    var who = p[3] === 'root' ? COLORS.root : COLORS.user;
    return highlightKeywords(p[1]) + p[2] + wrap(who, p[3] + '@' + p[4]) + p[5] + wrap(COLORS.path, p[6]) + p[7] + wrap(COLORS.sigil, p[8]) + p[9];
  }

  function Highlighter() {
    this.enabled = true;
    this.decoder = new TextDecoder('utf-8');
    this.mode = 0;          // 0 texte, 1 ESC, 2 CSI, 3 OSC/DCS, 4 ESC dans OSC/DCS, 5 ESC intermédiaire
    this.csi = '';
    this.sgrDefault = true; // aucun attribut SGR actif côté serveur
    this.alt = false;       // écran alterné (applications plein écran)
    this.line = '';         // texte brut de la ligne courante
    this.inCommand = false; // après une invite détectée, jusqu'au saut de ligne
    this.lineOwned = true;  // ligne courante émise sans couleur serveur ni déplacement de curseur
  }

  Highlighter.prototype.reset = function () {
    this.mode = 0; this.csi = ''; this.sgrDefault = true; this.attrs = {}; this.alt = false; this.line = ''; this.inCommand = false; this.lineOwned = true; this.lineColored = false;
  };

  // suit chaque attribut SGR : less/systemctl les désactivent un par un (27, 39, 22…) au lieu d'un reset complet
  var SGR_OFF = { 22: [1, 2], 23: [3], 24: [4], 25: [5, 6], 27: [7], 28: [8], 29: [9], 39: ['fg'], 49: ['bg'], 59: ['ul'] };
  Highlighter.prototype.onSgr = function (params) {
    var attrs = this.attrs || (this.attrs = {});
    var list = params === '' ? ['0'] : params.split(/[;:]/);
    for (var i = 0; i < list.length; i++) {
      var n = list[i] === '' ? 0 : parseInt(list[i], 10);
      if (n === 0) { this.attrs = attrs = {}; }
      else if (SGR_OFF[n]) { SGR_OFF[n].forEach(function (k) { delete attrs[k]; }); }
      else if (n === 38 || n === 48 || n === 58) {
        attrs[n === 38 ? 'fg' : n === 48 ? 'bg' : 'ul'] = true;
        i += list[i + 1] === '5' ? 2 : list[i + 1] === '2' ? 4 : 0;
      }
      else if ((n >= 30 && n <= 37) || (n >= 90 && n <= 97)) { attrs.fg = true; }
      else if ((n >= 40 && n <= 47) || (n >= 100 && n <= 107)) { attrs.bg = true; }
      else if (n === 21) { delete attrs[1]; attrs[4] = true; }
      else { attrs[n] = true; }
    }
    this.sgrDefault = Object.keys(attrs).length === 0;
  };

  Highlighter.prototype.onCsi = function (seq) {
    var final = seq.charAt(seq.length - 1);
    var params = seq.slice(0, -1);
    if (final === 'm') { this.onSgr(params); return; }
    if (CURSOR_MOVES.indexOf(final) >= 0) { this.lineOwned = false; }
    if ((final === 'h' || final === 'l') && params.charAt(0) === '?') {
      var modes = params.slice(1).split(';');
      if (modes.indexOf('1049') >= 0 || modes.indexOf('1047') >= 0 || modes.indexOf('47') >= 0) {
        this.alt = final === 'h';
        this.inCommand = false;
      }
    }
  };

  Highlighter.prototype.flushRun = function (run, out) {
    if (!run) { return; }
    var plain = this.alt || !this.sgrDefault;
    var candidate = this.line + run;
    // invite (suivie ou non d'une commande) qui se termine dans ce morceau : readline réaffiche souvent tout d'un bloc
    var head = plain ? null : PROMPT_HEAD.exec(candidate);
    if (head && head[0].length <= this.line.length) { head = null; }
    if (head && (this.line === '' || (this.lineOwned && candidate.length <= 160))) {
      var rest = candidate.slice(head[0].length);
      out.push((this.line === '' ? '' : String.fromCharCode(13)) + highlightPrompt(head[0]) + (rest ? wrap(COLORS.command, rest) : ''));
      this.inCommand = true;
    } else if (head && !plain && this.lineColored) {
      // invite colorée par le serveur suivie de la commande dans le même paquet : seule la commande est colorée
      var cmd = candidate.slice(head[0].length);
      out.push(run.slice(0, run.length - cmd.length) + (cmd ? wrap(COLORS.command, cmd) : ''));
      this.inCommand = true;
    } else if (plain) {
      if (!this.alt) { this.lineColored = true; }
      this.lineOwned = false;
      out.push(run);
    } else if (this.inCommand) {
      out.push(wrap(COLORS.command, run));
    } else {
      var prompt = null;
      if (PROMPT.test(candidate)) {
        prompt = highlightPrompt(run);
        if (prompt === null && this.lineOwned && candidate.length <= 80) {
          prompt = String.fromCharCode(13) + highlightPrompt(candidate); // invite reçue en plusieurs paquets : réécrit la ligne
        }
      }
      out.push(prompt !== null ? prompt : highlightKeywords(run));
    }
    this.line = (this.line + run).slice(-512);
    if (!this.alt && PROMPT.test(this.line)) { this.inCommand = true; }
  };

  // bytes (Uint8Array) -> chaîne enrichie de séquences SGR
  Highlighter.prototype.process = function (bytes) {
    var text = this.decoder.decode(bytes, { stream: true });
    var out = [];
    var run = '';
    for (var i = 0; i < text.length; i++) {
      var ch = text.charAt(i);
      var code = text.charCodeAt(i);
      switch (this.mode) {
        case 0:
          if (code === 0x1b) {
            this.flushRun(run, out); run = '';
            out.push(ch); this.mode = 1;
          } else if (code < 0x20 && code !== 0x09) {
            this.flushRun(run, out); run = '';
            out.push(ch);
            if (code === 0x0a) { this.line = ''; this.inCommand = false; this.lineOwned = true; this.lineColored = false; }
            else if (code === 0x0d) { this.line = ''; this.lineOwned = true; this.lineColored = false; }
          } else {
            run += ch;
          }
          break;
        case 1:
          out.push(ch);
          if (ch === '[') { this.mode = 2; this.csi = ''; }
          else if (ch === ']' || ch === 'P' || ch === 'X' || ch === '^' || ch === '_') { this.mode = 3; }
          else if ('()*+-./#% '.indexOf(ch) >= 0) { this.mode = 5; }
          else { this.mode = 0; }
          break;
        case 2:
          out.push(ch);
          this.csi += ch;
          if (code >= 0x40 && code <= 0x7e) { this.onCsi(this.csi); this.mode = 0; }
          else if (this.csi.length > 64) { this.mode = 0; }
          break;
        case 3:
          out.push(ch);
          if (code === 0x07) { this.mode = 0; } else if (code === 0x1b) { this.mode = 4; }
          break;
        case 4:
          out.push(ch);
          this.mode = ch === '\\' ? 0 : 3;
          break;
        default:
          out.push(ch);
          this.mode = 0;
          break;
      }
    }
    this.flushRun(run, out);
    return out.join('');
  };

  window.TermHighlight = { create: function () { return new Highlighter(); } };
})();
