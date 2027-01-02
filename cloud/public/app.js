(function () {
  "use strict";

  var state = {
    lang: (localStorage.getItem("porttrip_lang") === "en") ? "en" : "zh",
    nickname: localStorage.getItem("porttrip_nickname") || "PortTrader",
    gameLoaded: false,
    apiState: "loading",
    lastUpdated: "",
  };

  function t(key) {
    var dict = (window.PORTTRIP_I18N && window.PORTTRIP_I18N[state.lang]) || {};
    return dict[key] || key;
  }

  function fmtUsd(val) {
    var n = Number(val);
    if (!Number.isFinite(n)) return "--";
    var abs = Math.abs(Math.round(n)).toLocaleString("en-US");
    return (n < 0 ? "-$" : "$") + abs;
  }

  function fmtBytes(bytes) {
    var b = Number(bytes) || 0;
    if (b >= 1024 * 1024) return (b / (1024 * 1024)).toFixed(2) + " MiB";
    if (b >= 1024) return (b / 1024).toFixed(1) + " KiB";
    return b + " B";
  }

  function sanitizeNick(raw) {
    var s = String(raw || "").normalize("NFKC").replace(/\s+/g, " ").trim();
    if (s.length < 1 || s.length > 24) return null;
    if (!/^[\u4e00-\u9fffa-zA-Z0-9 _\-·.]{1,24}$/.test(s)) return null;
    return s;
  }

  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.textContent = String(text);
    return node;
  }

  function setStatus(mode, customText) {
    state.apiState = mode;
    var pill = document.getElementById("api-status-pill");
    var txt = document.getElementById("api-status-text");
    pill.className = "status-pill is-" + mode;
    var map = {
      loading: t("statusLoading"),
      online: t("statusOnline"),
      offline: t("statusOffline"),
      error: t("statusError"),
      syncing: t("statusSyncing"),
    };
    txt.textContent = customText || map[mode] || mode;
  }

  function applyLang() {
    document.documentElement.lang = state.lang === "zh" ? "zh-CN" : "en";
    document.getElementById("btn-lang-zh").classList.toggle("active", state.lang === "zh");
    document.getElementById("btn-lang-en").classList.toggle("active", state.lang === "en");

    document.querySelectorAll("[data-i18n]").forEach(function (node) {
      var k = node.getAttribute("data-i18n");
      if (k) node.textContent = t(k);
    });
    document.querySelectorAll("[data-i18n-placeholder]").forEach(function (node) {
      var k = node.getAttribute("data-i18n-placeholder");
      if (k) node.setAttribute("placeholder", t(k));
    });
    setStatus(state.apiState);
    if (typeof syncFsButtonLabel === "function") syncFsButtonLabel();
  }

  async function fetchJson(url) {
    var res = await fetch(url, { cache: "no-store" });
    if (!res.ok) throw new Error("HTTP " + res.status);
    return res.json();
  }

  function renderLedger(data) {
    var container = document.getElementById("ledger-container");
    container.innerHTML = "";
    var items = (data && data.items) || [];
    if (items.length === 0) {
      container.appendChild(el("div", "empty-state", t("ledgerEmpty")));
      return;
    }

    var table = document.createElement("table");
    var thead = document.createElement("thead");
    var hr = document.createElement("tr");
    [
      "colSession", "colPlayer", "colDeal", "colTariff",
      "colNet", "colMargin", "colRank", "colSource", "colTime"
    ].forEach(function (k, idx) {
      var th = el("th", (idx === 4 || idx === 5) ? "num" : "", t(k));
      hr.appendChild(th);
    });
    thead.appendChild(hr);
    table.appendChild(thead);

    var tbody = document.createElement("tbody");
    items.forEach(function (r) {
      var tr = document.createElement("tr");

      var tdCode = el("td", "", r.session_code);
      tdCode.style.fontFamily = "var(--font-mono)";
      tdCode.style.fontSize = "0.78rem";
      tr.appendChild(tdCode);

      tr.appendChild(el("td", "", r.nickname));
      var dealTd = document.createElement("td");
      dealTd.appendChild(document.createTextNode(r.buyer_code + " · " + r.grade + " · " + r.incoterm + " · " + r.pay_term));
      if (Number(r.used_auto_drive) === 1) {
        dealTd.appendChild(document.createTextNode(" "));
        dealTd.appendChild(el("span", "badge badge-plat", t("assistTag")));
      }
      tr.appendChild(dealTd);

      var tariffTxt = r.mfn_tariff_cost > 0 ? t("mfnTag") : (r.used_co_fta ? t("ftaTag") : t("stdTag"));
      var tdTariff = document.createElement("td");
      var tBadge = el("span", "badge " + (r.mfn_tariff_cost > 0 ? "badge-rank-F" : "badge-rank-A"), tariffTxt);
      tdTariff.appendChild(tBadge);
      tr.appendChild(tdTariff);

      var tdNet = el("td", "num " + (Number(r.net_profit) >= 0 ? "pos" : "neg"), fmtUsd(r.net_profit));
      tr.appendChild(tdNet);

      tr.appendChild(el("td", "num", Number(r.net_margin_pct).toFixed(1) + "% / " + Number(r.roe_pct).toFixed(1) + "%"));

      var tdRank = document.createElement("td");
      tdRank.appendChild(el("span", "badge badge-rank-" + r.rank_grade, r.rank_grade));
      tr.appendChild(tdRank);

      var tdPlat = document.createElement("td");
      tdPlat.appendChild(el("span", "badge badge-plat", r.client_platform));
      tr.appendChild(tdPlat);

      var shortTime = String(r.created_at_iso || "").slice(0, 16).replace("T", " ");
      tr.appendChild(el("td", "", shortTime));

      tbody.appendChild(tr);
    });
    table.appendChild(tbody);
    container.appendChild(table);
  }

  function renderBoard(data) {
    var container = document.getElementById("board-container");
    container.innerHTML = "";
    var items = (data && data.items) || [];
    if (items.length === 0) {
      container.appendChild(el("div", "empty-state", t("boardEmpty")));
      return;
    }

    var table = document.createElement("table");
    var thead = document.createElement("thead");
    var hr = document.createElement("tr");
    ["colPos", "colPlayer", "colBestNet", "colRank", "colRuns", "colSource"].forEach(function (k, idx) {
      hr.appendChild(el("th", (idx === 2 || idx === 4) ? "num" : "", t(k)));
    });
    thead.appendChild(hr);
    table.appendChild(thead);

    var tbody = document.createElement("tbody");
    items.forEach(function (r) {
      var tr = document.createElement("tr");
      tr.appendChild(el("td", "num", "#" + r.position));
      var pTd = document.createElement("td");
      pTd.appendChild(document.createTextNode(r.nickname));
      if (r.usedAutoDrive) {
        pTd.appendChild(document.createTextNode(" "));
        pTd.appendChild(el("span", "badge badge-plat", t("assistTag")));
      }
      tr.appendChild(pTd);
      tr.appendChild(el("td", "num " + (Number(r.bestNetProfit) >= 0 ? "pos" : "neg"), fmtUsd(r.bestNetProfit)));
      var tdRank = document.createElement("td");
      tdRank.appendChild(el("span", "badge badge-rank-" + r.bestRank, r.bestRank));
      tr.appendChild(tdRank);
      tr.appendChild(el("td", "num", String(r.runCount)));
      var tdPlat = document.createElement("td");
      tdPlat.appendChild(el("span", "badge badge-plat", (r.platforms || []).join(",")));
      tr.appendChild(tdPlat);
      tbody.appendChild(tr);
    });
    table.appendChild(tbody);
    container.appendChild(table);
  }

  function renderBarChart(containerId, rows, colorClass) {
    var box = document.getElementById(containerId);
    box.innerHTML = "";
    if (!rows || rows.length === 0) {
      box.appendChild(el("div", "nick-msg", "--"));
      return;
    }
    var maxCnt = rows.reduce(function (m, r) { return Math.max(m, Number(r.cnt) || 0); }, 1);
    rows.forEach(function (r) {
      var row = el("div", "bar-row");
      row.appendChild(el("span", "", r.label));
      var track = el("div", "bar-track");
      var fill = el("div", "bar-fill " + (colorClass || ""));
      fill.style.width = Math.max(4, Math.round(((Number(r.cnt) || 0) / maxCnt) * 100)) + "%";
      track.appendChild(fill);
      row.appendChild(track);
      var rightTxt = r.cnt + (r.avg_profit !== undefined ? " · " + fmtUsd(r.avg_profit) : "");
      row.appendChild(el("span", "num", rightTxt));
      box.appendChild(row);
    });
  }

  function renderStats(data) {
    var s = (data && data.summary) || {};
    var total = Number(s.total_sessions) || 0;
    document.getElementById("kpi-runs").textContent = String(total);
    document.getElementById("kpi-avg-profit").textContent = total > 0 ? fmtUsd(s.avg_net_profit) : "--";
    var coRate = total > 0 ? ((Number(s.co_adopted_count) || 0) * 100 / total).toFixed(1) + "%" : "--";
    document.getElementById("kpi-co-rate").textContent = coRate;
    document.getElementById("kpi-avg-margin").textContent = total > 0 ? Number(s.avg_margin_pct || 0).toFixed(1) + "%" : "--";

    var rankOrder = ["S", "A", "B", "C", "D", "F"];
    var rankMap = {};
    ((data && data.byRank) || []).forEach(function (r) { rankMap[r.label] = Number(r.cnt) || 0; });
    var rankRows = rankOrder.map(function (k) { return { label: "Rank " + k, cnt: rankMap[k] || 0 }; }).filter(function (r) { return r.cnt > 0; });

    renderBarChart("chart-rank", rankRows, "");
    renderBarChart("chart-incoterm", (data && data.byIncoterm) || [], "accent");
    renderBarChart("chart-pay", (data && data.byPayTerm) || [], "teal");
    renderBarChart("chart-platform", (data && data.byPlatform) || [], "");

    var meta = document.getElementById("stats-meta");
    var ts = data && data.updatedAtIso ? String(data.updatedAtIso).slice(11, 19) + " UTC" : "";
    meta.textContent = t("rejectedLabel") + (data.rejectedSubmissions || 0) + (ts ? " · " + t("updatedAt") + " " + ts : "");
  }

  async function refreshAllData() {
    setStatus("syncing");
    var q = encodeURIComponent(document.getElementById("filter-search").value.trim());
    var rank = encodeURIComponent(document.getElementById("filter-rank").value);
    var plat = encodeURIComponent(document.getElementById("filter-plat").value);
    try {
      var results = await Promise.all([
        fetchJson("/api/health"),
        fetchJson("/api/ledger?limit=50&q=" + q + "&rank=" + rank + "&platform=" + plat),
        fetchJson("/api/leaderboard?limit=20"),
        fetchJson("/api/stats"),
      ]);
      if (results[0] && results[0].ok) {
        setStatus("online");
      } else {
        setStatus("error");
      }
      renderLedger(results[1]);
      renderBoard(results[2]);
      renderStats(results[3]);
    } catch (err) {
      var isOffline = !navigator.onLine;
      setStatus(isOffline ? "offline" : "error");
      var lc = document.getElementById("ledger-container");
      lc.innerHTML = "";
      lc.appendChild(el("div", "empty-state", t("errLoad") + " " + (err.message || err)));
      var bc = document.getElementById("board-container");
      bc.innerHTML = "";
      bc.appendChild(el("div", "empty-state", t("statusOffline")));
    }
  }

  async function loadAssetManifests() {
    // Win64 download metadata
    try {
      var dl = await fetchJson("/api/download/info");
      var meta = document.getElementById("dl-meta");
      meta.innerHTML = "";
      meta.appendChild(el("span", "", dl.fileName));
      meta.appendChild(el("span", "", fmtBytes(dl.totalBytes)));
      meta.appendChild(el("span", "", "Parts: " + ((dl.parts && dl.parts.length) || 1)));
      if (dl.sha256) meta.appendChild(el("span", "", "SHA256: " + dl.sha256.slice(0, 16) + "…"));
      document.getElementById("btn-download-win64").removeAttribute("aria-disabled");
      document.getElementById("dl-status").textContent = "";
    } catch {
      document.getElementById("btn-download-win64").setAttribute("aria-disabled", "true");
      document.getElementById("dl-status").textContent = t("dlUnavailable");
    }

    // 3D OBJ Model metadata
    try {
      var m = await fetchJson("/api/model/info");
      var mm = document.getElementById("model-meta");
      mm.innerHTML = "";
      mm.appendChild(el("span", "", m.format || "OBJ+MTL"));
      mm.appendChild(el("span", "", (m.vertices || 0) + " verts"));
      mm.appendChild(el("span", "", (m.triangles || 0) + " tris"));
      mm.appendChild(el("span", "", fmtBytes(m.objBytes || 0)));
    } catch {
      // Optional metadata unavailable
    }
  }

  function launchWebGlGame() {
    var wrap = document.getElementById("game-frame-wrap");
    var existing = document.getElementById("unity-iframe");
    if (existing) existing.remove();
    var ph = document.getElementById("game-placeholder");
    if (ph) ph.hidden = true;

    var iframe = document.createElement("iframe");
    iframe.id = "unity-iframe";
    iframe.title = "PortTrip r7 3D WebGL Simulation";
    iframe.allow = "fullscreen; autoplay; gamepad";
    var url = "/game/?nick=" + encodeURIComponent(state.nickname) + "&lang=" + state.lang.toUpperCase();
    iframe.src = url;
    wrap.appendChild(iframe);
    state.gameLoaded = true;
    document.getElementById("btn-reload-game").hidden = false;
  }

  function initEvents() {
    document.getElementById("btn-lang-zh").addEventListener("click", function () {
      state.lang = "zh";
      localStorage.setItem("porttrip_lang", "zh");
      applyLang();
      refreshAllData();
    });
    document.getElementById("btn-lang-en").addEventListener("click", function () {
      state.lang = "en";
      localStorage.setItem("porttrip_lang", "en");
      applyLang();
      refreshAllData();
    });

    var nickInput = document.getElementById("nick-input");
    nickInput.value = state.nickname;
    document.getElementById("nick-form").addEventListener("submit", function (ev) {
      ev.preventDefault();
      var clean = sanitizeNick(nickInput.value);
      var msg = document.getElementById("nick-msg");
      if (!clean) {
        msg.className = "nick-msg err";
        msg.textContent = t("nickErr");
        return;
      }
      state.nickname = clean;
      nickInput.value = clean;
      localStorage.setItem("porttrip_nickname", clean);
      msg.className = "nick-msg ok";
      msg.textContent = t("nickSaved");
      var iframe = document.getElementById("unity-iframe");
      if (iframe && iframe.contentWindow) {
        iframe.contentWindow.postMessage({ type: "porttrip:nickname", nickname: clean }, window.location.origin);
      }
    });

    document.getElementById("btn-launch-game").addEventListener("click", launchWebGlGame);
    document.getElementById("btn-reload-game").addEventListener("click", launchWebGlGame);
    var fsBtn = document.getElementById("btn-fullscreen-game");
    function isPortalFs() {
      return !!(document.fullscreenElement || document.webkitFullscreenElement);
    }
    function syncFsButtonLabel() {
      var fs = isPortalFs();
      var span = fsBtn.querySelector("[data-i18n]");
      if (span) span.textContent = t(fs ? "exitFullscreenBtn" : "fullscreenBtn");
      var pill = document.getElementById("btn-portal-fs-exit");
      if (pill) pill.hidden = !fs;
    }
    function togglePortalFullscreen() {
      var wrap = document.getElementById("game-frame-wrap");
      if (isPortalFs()) {
        var ex = document.exitFullscreen || document.webkitExitFullscreen;
        if (ex) { var p = ex.call(document); if (p && p.catch) p.catch(function () {}); }
      } else {
        var rq = wrap.requestFullscreen || wrap.webkitRequestFullscreen;
        if (rq) { var p2 = rq.call(wrap); if (p2 && p2.catch) p2.catch(function () {}); }
      }
    }
    function exitPortalFullscreen() {
      if (isPortalFs()) {
        var ex = document.exitFullscreen || document.webkitExitFullscreen;
        if (ex) { var p = ex.call(document); if (p && p.catch) p.catch(function () {}); }
      }
    }
    fsBtn.addEventListener("click", togglePortalFullscreen);
    var exitPill = document.getElementById("btn-portal-fs-exit");
    if (exitPill) exitPill.addEventListener("click", exitPortalFullscreen);
    ["fullscreenchange", "webkitfullscreenchange"].forEach(function (evName) {
      document.addEventListener(evName, syncFsButtonLabel);
    });

    document.getElementById("btn-refresh-all").addEventListener("click", refreshAllData);
    document.getElementById("filter-rank").addEventListener("change", refreshAllData);
    document.getElementById("filter-plat").addEventListener("change", refreshAllData);
    var searchTimer = null;
    document.getElementById("filter-search").addEventListener("input", function () {
      clearTimeout(searchTimer);
      searchTimer = setTimeout(refreshAllData, 280);
    });

    // Listen for live sync & fullscreen messages from the embedded Unity WebGL iframe
    window.addEventListener("message", function (ev) {
      if (ev.origin !== window.location.origin) return;
      if (ev.data && ev.data.type === "porttrip:synced") {
        refreshAllData();
      } else if (ev.data && ev.data.type === "porttrip:toggle-fullscreen") {
        togglePortalFullscreen();
      } else if (ev.data && ev.data.type === "porttrip:exit-fullscreen") {
        exitPortalFullscreen();
      }
    });

    window.addEventListener("online", refreshAllData);
    window.addEventListener("offline", function () { setStatus("offline"); });
  }

  applyLang();
  initEvents();
  refreshAllData();
  loadAssetManifests();
})();
