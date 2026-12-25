(() => {
  "use strict";

  let DATA = null;
  let SPEC_MD = "";
  let knownTypes = new Set();
  let activeCat = "ALL";
  let activeTag = "ALL";
  let searchQuery = "";
  let configFilter = "";

  const toastEl = document.getElementById("gbot-toast");
  let toastTimer = null;

  function toast(msg) {
    if (!toastEl) return;
    toastEl.textContent = msg;
    toastEl.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => toastEl.classList.remove("show"), 1900);
  }

  async function copyText(text, label) {
    try {
      await navigator.clipboard.writeText(text);
      toast(label || "Copied to clipboard");
    } catch {
      const ta = document.createElement("textarea");
      ta.value = text;
      ta.style.position = "fixed";
      ta.style.opacity = "0";
      document.body.appendChild(ta);
      ta.select();
      document.execCommand("copy");
      ta.remove();
      toast(label || "Copied to clipboard");
    }
  }

  function esc(str) {
    return String(str ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function defaultValueForType(type, rawDefault) {
    if (rawDefault !== null && rawDefault !== undefined && rawDefault !== "") {
      if (rawDefault === "true") return true;
      if (rawDefault === "false") return false;
      if (/^-?\d+$/.test(rawDefault)) return parseInt(rawDefault, 10);
      if (rawDefault.startsWith('"') && rawDefault.endsWith('"')) {
        return rawDefault.slice(1, -1);
      }
    }
    const t = String(type || "");
    if (t === "bool") return false;
    if (t === "int") return 0;
    if (t === "string") return "";
    if (t === "ItemType") return 0;
    if (t.includes("Quest")) {
      return {
        "$type": "Grimoire.Game.Data.Quest, Grimoire",
        "QuestID": 1234
      };
    }
    if (t === "Action" || t === "State" || t === "Types" || t === "IndexCommand" || t === "CommandType" || t === "SpecialMode" || t === "option") {
      return 0;
    }
    return "";
  }

  function buildSnippet(cmd) {
    const obj = { "$type": cmd.dollarType };
    if (cmd.isStatement) {
      if (cmd.tag) obj.Tag = cmd.tag;
      if (cmd.text) obj.Text = cmd.text;
      obj.Value1 = cmd.desc1 ? `<${cmd.desc1}>` : "";
      obj.Value2 = cmd.desc2 ? `<${cmd.desc2}>` : "";
    } else if (Array.isArray(cmd.props)) {
      for (const p of cmd.props) {
        if (p.type === "PacketSpammer" || String(p.type).includes("read-only")) continue;
        obj[p.name] = defaultValueForType(p.type, p.default);
      }
    }
    return JSON.stringify(obj, null, 2);
  }

  function renderStats() {
    if (!DATA) return;
    const set = (id, val) => {
      const el = document.getElementById(id);
      if (el) el.textContent = val;
    };
    set("stat-total", DATA.meta.totalCommands);
    set("stat-actions", DATA.meta.actionCount);
    set("stat-statements", DATA.meta.statementCount);
    set("stat-config", DATA.configProps.length);
    set("stat-enums", DATA.enums.length);
    set("toc-actions-count", DATA.meta.actionCount);
    set("toc-statements-count", DATA.meta.statementCount);
    set("toc-config-count", DATA.configProps.length);
    set("toc-enums-count", DATA.enums.length);
  }

  function renderConfigTable() {
    const tbody = document.getElementById("config-tbody");
    if (!tbody || !DATA) return;
    const q = configFilter.trim().toLowerCase();
    const rows = DATA.configProps.filter((p) => {
      if (!q) return true;
      return (
        p.name.toLowerCase().includes(q) ||
        p.type.toLowerCase().includes(q) ||
        p.desc.toLowerCase().includes(q)
      );
    });
    tbody.innerHTML = rows
      .map(
        (p) => `
      <tr>
        <td><code>${esc(p.name)}</code></td>
        <td><code>${esc(p.type)}</code></td>
        <td><code>${esc(p.default)}</code></td>
        <td>${esc(p.desc)}</td>
      </tr>`
      )
      .join("");
  }

  function renderEnums() {
    const wrap = document.getElementById("enum-grid");
    if (!wrap || !DATA) return;
    wrap.innerHTML = DATA.enums
      .map(
        (en) => `
      <div class="enum-item">
        <h3>${esc(en.name)}</h3>
        <p class="enum-full">${esc(en.fullName)}</p>
        <ul>${en.values.map((v) => `<li>${esc(v)}</li>`).join("")}</ul>
      </div>`
      )
      .join("");
  }

  function renderCategoryPills() {
    const row = document.getElementById("cat-pills");
    if (!row || !DATA) return;
    const counts = {
      ALL: DATA.commands.length,
      Combat: 0,
      Item: 0,
      Map: 0,
      Misc: 0,
      Quest: 0,
      "Misc/Statements": 0
    };
    for (const c of DATA.commands) {
      counts[c.category] = (counts[c.category] || 0) + 1;
    }
    const order = [
      ["ALL", "All Commands"],
      ["Combat", "Combat"],
      ["Item", "Item"],
      ["Map", "Map"],
      ["Misc", "Misc"],
      ["Quest", "Quest"],
      ["Misc/Statements", "Statements (IF)"]
    ];
    row.innerHTML = order
      .map(
        ([key, label]) => `
      <button type="button" class="pill-btn ${activeCat === key ? "active" : ""}" data-cat="${esc(key)}">
        ${esc(label)} (${counts[key] || 0})
      </button>`
      )
      .join("");

    row.querySelectorAll("[data-cat]").forEach((btn) => {
      btn.addEventListener("click", () => {
        activeCat = btn.getAttribute("data-cat");
        if (activeCat !== "Misc/Statements") activeTag = "ALL";
        renderCategoryPills();
        renderTagPills();
        renderCommands();
      });
    });
  }

  function renderTagPills() {
    const row = document.getElementById("tag-pills");
    if (!row || !DATA) return;
    if (activeCat !== "Misc/Statements" && activeCat !== "ALL") {
      row.hidden = true;
      return;
    }
    const tags = {};
    for (const c of DATA.commands) {
      if (c.isStatement && c.tag) {
        tags[c.tag] = (tags[c.tag] || 0) + 1;
      }
    }
    const sorted = Object.keys(tags).sort();
    row.hidden = false;
    row.innerHTML =
      `<span class="filter-label">IF tag:</span>` +
      `<button type="button" class="pill-btn tag-pill ${activeTag === "ALL" ? "active" : ""}" data-tag="ALL">All</button>` +
      sorted
        .map(
          (t) =>
            `<button type="button" class="pill-btn tag-pill ${activeTag === t ? "active" : ""}" data-tag="${esc(t)}">${esc(t)} (${tags[t]})</button>`
        )
        .join("");

    row.querySelectorAll("[data-tag]").forEach((btn) => {
      btn.addEventListener("click", () => {
        activeTag = btn.getAttribute("data-tag");
        if (activeTag !== "ALL") activeCat = "Misc/Statements";
        renderCategoryPills();
        renderTagPills();
        renderCommands();
      });
    });
  }

  function renderCommands() {
    const grid = document.getElementById("cmd-grid");
    const countEl = document.getElementById("cmd-match-count");
    if (!grid || !DATA) return;

    const q = searchQuery.trim().toLowerCase();
    const list = DATA.commands.filter((c) => {
      if (activeCat !== "ALL" && c.category !== activeCat) return false;
      if (activeTag !== "ALL" && c.tag !== activeTag) return false;
      if (!q) return true;
      const hay = [
        c.className,
        c.dollarType,
        c.category,
        c.tag || "",
        c.text || "",
        c.desc1 || "",
        c.desc2 || "",
        c.note || "",
        (c.props || []).map((p) => `${p.name} ${p.type}`).join(" ")
      ]
        .join(" ")
        .toLowerCase();
      return hay.includes(q);
    });

    if (countEl) {
      countEl.textContent = `Showing ${list.length} of ${DATA.commands.length}`;
    }

    if (list.length === 0) {
      grid.innerHTML = `<p style="color:var(--text-muted);grid-column:1/-1;">No commands match "${esc(searchQuery)}".</p>`;
      return;
    }

    grid.innerHTML = list
      .map((c) => {
        const catLabel = c.isStatement ? `IF · ${c.tag || "Statement"}` : c.category;
        let propsHtml = "";
        if (c.isStatement) {
          propsHtml = `
            <p class="cmd-props">
              <span class="cmd-prop"><strong>Text</strong>: ${esc(c.text || "-")}</span>
              <span class="cmd-prop"><strong>Value1</strong>: ${esc(c.desc1 || "unused")}</span>
              <span class="cmd-prop"><strong>Value2</strong>: ${esc(c.desc2 || "unused")}</span>
            </p>`;
        } else if (c.props && c.props.length > 0) {
          propsHtml = `
            <p class="cmd-props">
              ${c.props
              .map(
                (p) =>
                  `<span class="cmd-prop"><strong>${esc(p.name)}</strong>: ${esc(p.type)}${p.default !== null && p.default !== undefined && p.default !== "" ? ` = ${esc(p.default)}` : ""}</span>`
              )
              .join("")}
            </p>`;
        }

        return `
          <article class="cmd-row">
            <div class="cmd-row-head">
              <div class="cmd-title-group">
                <h3 class="cmd-name">${esc(c.className)}</h3>
                <span class="cmd-cat ${c.isStatement ? "stmt" : ""}">${esc(catLabel)}</span>
              </div>
              <div class="cmd-row-actions">
                <button type="button" class="copy-mini" data-copy-type="${esc(c.dollarType)}">Copy $type</button>
                <button type="button" class="copy-mini" data-copy-json="${esc(c.dollarType)}">Copy JSON</button>
              </div>
            </div>
            <p class="cmd-type">${esc(c.dollarType)}</p>
            ${c.note ? `<p class="cmd-desc">${esc(c.note)}</p>` : ""}
            ${propsHtml}
          </article>`;
      })
      .join("");

    grid.querySelectorAll("[data-copy-type]").forEach((btn) => {
      btn.addEventListener("click", () => {
        copyText(btn.getAttribute("data-copy-type"), "Copied $type");
      });
    });

    grid.querySelectorAll("[data-copy-json]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const dt = btn.getAttribute("data-copy-json");
        const cmd = DATA.commands.find((x) => x.dollarType === dt);
        if (cmd) copyText(buildSnippet(cmd), `Copied ${cmd.className} JSON`);
      });
    });
  }

  function validateGbotJson(raw) {
    const errors = [];
    const warnings = [];
    let obj;
    try {
      obj = JSON.parse(raw);
    } catch (e) {
      return { ok: false, errors: [`Invalid JSON syntax: ${e.message}`], warnings };
    }

    const normAssembly = (t) =>
      typeof t === "string" ? t.replace(/,\s*GrimCodex Ruffle(?=\]|$)/gi, ", Grimoire") : t;

    const rootNorm = normAssembly(obj["$type"]);
    if (rootNorm !== "Grimoire.Botting.Configuration, Grimoire") {
      errors.push(`Root "$type" must be "Grimoire.Botting.Configuration, Grimoire" (got: ${JSON.stringify(obj["$type"])}).`);
    } else if (obj["$type"] !== rootNorm) {
      warnings.push(`Root "$type" uses legacy assembly "GrimCodex Ruffle" (works via binder, prefer "Grimoire" for compatibility).`);
    }

    const listChecks = [
      ["Commands", "System.Collections.Generic.List`1[[Grimoire.Botting.IBotCommand, Grimoire]], mscorlib"],
      ["Skills", "System.Collections.Generic.List`1[[Grimoire.Game.Data.Skill, Grimoire]], mscorlib"],
      ["Quests", "System.Collections.Generic.List`1[[Grimoire.Game.Data.Quest, Grimoire]], mscorlib"],
      ["Boosts", "System.Collections.Generic.List`1[[Grimoire.Game.Data.InventoryItem, Grimoire]], mscorlib"],
      ["Drops", "System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib"],
      ["NotifyUponDrop", "System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib"],
      ["Items", "System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib"]
    ];

    for (const [key, expectedType] of listChecks) {
      if (!(key in obj)) continue;
      const val = obj[key];
      if (!val || typeof val !== "object" || Array.isArray(val)) {
        errors.push(`"${key}" must be wrapped in { "$type": "${expectedType}", "$values": [...] } instead of a plain array.`);
        continue;
      }
      if (normAssembly(val["$type"]) !== expectedType) {
        warnings.push(`"${key}.$type" is ${JSON.stringify(val["$type"])}; expected "${expectedType}".`);
      }
      if (!Array.isArray(val["$values"])) {
        errors.push(`"${key}.$values" must be an array.`);
      }
    }

    const labels = new Set();
    const gotos = [];
    if (obj.Commands && Array.isArray(obj.Commands.$values)) {
      obj.Commands.$values.forEach((cmd, i) => {
        if (!cmd || typeof cmd !== "object") {
          errors.push(`Commands[${i}] is not an object.`);
          return;
        }
        const t = normAssembly(cmd["$type"]);
        if (!t) {
          errors.push(`Commands[${i}] is missing "$type".`);
          return;
        }
        if (knownTypes.size > 0 && !knownTypes.has(t)) {
          errors.push(`Commands[${i}] uses unknown "$type": "${cmd["$type"]}" (GrimCodex cannot deserialize this type).`);
        }
        if (t === "Grimoire.Botting.Commands.Misc.CmdLabel, Grimoire" && cmd.Name) {
          labels.add(cmd.Name);
        }
        if (t === "Grimoire.Botting.Commands.Misc.CmdGotoLabel, Grimoire" && cmd.Label) {
          gotos.push({ idx: i, label: cmd.Label });
        }
        if (t === "Grimoire.Botting.Commands.Quest.CmdAcceptQuest, Grimoire" || t === "Grimoire.Botting.Commands.Quest.CmdCompleteQuest, Grimoire") {
          const cmdName = t.split(",")[0].split(".").pop();
          if (!cmd.Quest || typeof cmd.Quest !== "object") {
            errors.push(`Commands[${i}] (${cmdName}) has null Quest — throws NullReferenceException in ToString() and Execute(). Use nested "Quest": { "$type": "Grimoire.Game.Data.Quest, Grimoire", "QuestID": <int> }.`);
          } else if (!("QuestID" in cmd.Quest)) {
            errors.push(`Commands[${i}].Quest has no "QuestID" — Quest.cs binds [JsonProperty("QuestID")], so Id defaults to 0${"Id" in cmd.Quest ? ' ("Id" is ignored)' : ""}.`);
          }
        }
        if ("ItemType" in cmd && typeof cmd.ItemType !== "number" && cmd.ItemType !== "Items" && cmd.ItemType !== "TempItems") {
          errors.push(`Commands[${i}].ItemType must be 0 ("Items") or 1 ("TempItems"), got ${JSON.stringify(cmd.ItemType)}.`);
        }
      });

      for (const g of gotos) {
        if (!labels.has(g.label)) {
          warnings.push(`Commands[${g.idx}] jumps to label "${g.label}", which has no matching CmdLabel in this file.`);
        }
      }
    }

    if (obj.Quests && Array.isArray(obj.Quests.$values)) {
      obj.Quests.$values.forEach((q, i) => {
        if (q && "Id" in q && !("QuestID" in q)) {
          errors.push(`Quests[${i}] uses "Id" — Grimoire expects "QuestID" (integer)!`);
        }
      });
    }

    return {
      ok: errors.length === 0,
      errors,
      warnings,
      commandCount: obj.Commands && Array.isArray(obj.Commands.$values) ? obj.Commands.$values.length : 0
    };
  }

  function wireStaticControls() {
    const searchInput = document.getElementById("cmd-search");
    if (searchInput) {
      searchInput.addEventListener("input", () => {
        searchQuery = searchInput.value;
        renderCommands();
      });
    }

    const cfgInput = document.getElementById("config-search");
    if (cfgInput) {
      cfgInput.addEventListener("input", () => {
        configFilter = cfgInput.value;
        renderConfigTable();
      });
    }

    document.querySelectorAll("[data-copy-code]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const id = btn.getAttribute("data-copy-code");
        const pre = document.getElementById(id);
        if (pre) copyText(pre.textContent, "Copied code block");
      });
    });

    const SPEC_RAW_URL = "https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/docs/gbot-spec.md";
    const handleCopyFullSpec = () => {
      copyText(
        `Read this .gbot specification and follow every rule strictly: ${SPEC_RAW_URL}`,
        "Copied GitHub AI spec link!"
      );
    };

    const copyHeroBtn = document.getElementById("copy-full-spec-hero");
    if (copyHeroBtn) copyHeroBtn.addEventListener("click", handleCopyFullSpec);

    const modal = document.getElementById("verificator-modal");
    const openBtn = document.getElementById("open-verificator");
    const closeBtn = document.getElementById("close-verificator");
    const fileInput = document.getElementById("verif-file");
    const dropzone = document.getElementById("verif-dropzone");
    const fileNameEl = document.getElementById("verif-filename");
    const clearBtn = document.getElementById("clear-verif");
    const dlGbotBtn = document.getElementById("download-gbot");
    const valBtn = document.getElementById("run-validate");
    const valInput = document.getElementById("validator-input");
    const valOut = document.getElementById("validator-result");
    const previewList = document.getElementById("preview-list");
    const previewMeta = document.getElementById("preview-meta");
    const previewFilter = document.getElementById("preview-filter");
    const simToggleBtn = document.getElementById("sim-toggle");
    const simStepBtn = document.getElementById("sim-step");
    const simResetBtn = document.getElementById("sim-reset");
    const simStatusEl = document.getElementById("sim-status");

    let lastParsedObj = null;
    let simIndex = -1;
    let simTimer = null;
    let simRunning = false;
    let simVars = {};

    const shortClass = (t) => {
      if (typeof t !== "string") return "";
      const withoutAsm = t.split(",")[0].trim();
      const parts = withoutAsm.split(".");
      return parts[parts.length - 1] || withoutAsm;
    };

    const formatCmdHtml = (cmd, index, prevWasStmt) => {
      if (!cmd || typeof cmd !== "object") {
        return { text: `[${index}] (invalid command)`, html: `<span class="pv-idx">[${index}]</span> <span class="pv-warn">(invalid command)</span>`, isStmt: false, isBlank: false };
      }
      const cls = shortClass(cmd["$type"]);
      const idxHtml = prevWasStmt ? "" : `<span class="pv-idx">[${index}]</span>`;
      const idxTxt = prevWasStmt ? "" : `[${index}] `;

      // Detect StatementCommand (has Tag & Text or known statement)
      const isStmt = Boolean(cmd.Tag && cmd.Text && !["CmdBlank", "CmdBlank2", "CmdBlank3", "CmdLog", "CmdChange"].includes(cls));
      if (isStmt) {
        const v1 = cmd.Value1 ?? "";
        const v2 = cmd.Value2 ?? "";
        const lineText = `${idxTxt}${cmd.Text}: ${v1}${v2 ? ` ${v2}` : ""}`;
        const html = `${idxHtml}${esc(cmd.Text)}: <span class="pv-val">${esc(v1)}</span>${v2 ? ` <span class="pv-arg">${esc(v2)}</span>` : ""}`;
        return { text: lineText, html, isStmt: true, isBlank: false };
      }

      switch (cls) {
        case "CmdBlank":
          return { text: "", html: "", isStmt: false, isBlank: true };
        case "CmdBlank2":
          return { text: cmd.Text || "", html: `<span class="pv-comment">${esc(cmd.Text || "")}</span>`, isStmt: false, isBlank: false };
        case "CmdBlank3": {
          if (cmd.DisabledCommandJson) {
            try {
              const inner = JSON.parse(cmd.DisabledCommandJson);
              const innerRes = formatCmdHtml(inner, index, false);
              return { text: `(disabled) ${innerRes.text}`, html: `<span class="pv-disabled">${esc(innerRes.text)}</span>`, isStmt: false, isBlank: false };
            } catch {
              return { text: `${cmd.Text || "(disabled)"}`, html: `<span class="pv-disabled">${esc(cmd.Text || "(disabled command)")}</span>`, isStmt: false, isBlank: false };
            }
          }
          return { text: cmd.Text || "", html: `<span class="pv-comment">${esc(cmd.Text || "")}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdLabel": {
          const name = String(cmd.Name || "").toUpperCase();
          return { text: `[${name}]`, html: `<span class="pv-label">[${esc(name)}]</span>`, isStmt: false, isBlank: false };
        }
        case "CmdGotoLabel":
          return { text: `${idxTxt}Goto label: ${cmd.Label || ""}`, html: `${idxHtml}Goto label: <span class="pv-val">${esc(cmd.Label || "")}</span>`, isStmt: false, isBlank: false };
        case "CmdJoin": {
          const swf = cmd.MapSwf ? "[SWF] " : "";
          const tries = cmd.Try ?? 1;
          const map = cmd.Map || "";
          const cell = cmd.Cell || "Enter";
          const pad = cmd.Pad || "Spawn";
          return {
            text: `${idxTxt}Join: ${swf}[${tries}x] ${map} ${cell} ${pad}`,
            html: `${idxHtml}<span class="pv-verb-join">Join:</span> ${esc(swf)}<span class="pv-val">[${esc(tries)}x] ${esc(map)}</span> <span class="pv-arg">${esc(cell)} ${esc(pad)}</span>`,
            isStmt: false, isBlank: false
          };
        }
        case "CmdMoveToCell":
          return {
            text: `${idxTxt}Move to cell: ${cmd.Cell || ""}, ${cmd.Pad || ""}`,
            html: `${idxHtml}Move to cell: <span class="pv-arg">${esc(cmd.Cell || "")}, ${esc(cmd.Pad || "")}</span>`,
            isStmt: false, isBlank: false
          };
        case "CmdMoveToCell2": {
          if (cmd.stop) return { text: `${idxTxt}Stop Cell Jump`, html: `${idxHtml}Stop Cell Jump`, isStmt: false, isBlank: false };
          return {
            text: `${idxTxt}Start Jump and Find: ${cmd.target || "*"}`,
            html: `${idxHtml}Start Jump and Find: <span class="pv-val">${esc(cmd.target || "*")}</span>`,
            isStmt: false, isBlank: false
          };
        }
        case "CmdTravel":
          return {
            text: `${idxTxt}Travel: ${cmd.Map || ""} ${cmd.Cell || ""} ${cmd.Pad || ""}`,
            html: `${idxHtml}<span class="pv-verb-join">Travel:</span> <span class="pv-val">${esc(cmd.Map || "")}</span> <span class="pv-arg">${esc(cmd.Cell || "")} ${esc(cmd.Pad || "")}</span>`,
            isStmt: false, isBlank: false
          };
        case "CmdKill":
          return {
            text: `${idxTxt}Kill ${cmd.Monster || "*"}`,
            html: `${idxHtml}<span class="pv-verb-kill">Kill</span> <span class="pv-val">${esc(cmd.Monster || "*")}</span>`,
            isStmt: false, isBlank: false
          };
        case "CmdKillFor": {
          const itemType = cmd.ItemType === 1 ? "temp" : "inv";
          const q = cmd.QuestId ? `[Q:${cmd.QuestId}] ` : "";
          return {
            text: `${idxTxt}Kill for ${q}${cmd.ItemName || ""} [${cmd.Quantity || "1"}] (${itemType}) <- ${cmd.Monster || "*"}`,
            html: `${idxHtml}<span class="pv-verb-kill">Kill for</span> ${esc(q)}<span class="pv-val">${esc(cmd.ItemName || "")}</span> <span class="pv-arg">[${esc(cmd.Quantity || "1")}] (${itemType})</span> &larr; ${esc(cmd.Monster || "*")}`,
            isStmt: false, isBlank: false
          };
        }
        case "CmdShortHunt": {
          const itemType = cmd.ItemType === 1 ? "temp" : "inv";
          const q = cmd.QuestId ? `Quest [${cmd.QuestId}] ` : "";
          return {
            text: `${idxTxt}ShortHunt ${q}${cmd.Map || ""} ${cmd.Cell || ""}/${cmd.Pad || ""}: ${cmd.ItemName || ""} x${cmd.Quantity || "1"} (${itemType})`,
            html: `${idxHtml}<span class="pv-verb-kill">ShortHunt</span> ${esc(q)}<span class="pv-val">${esc(cmd.Map || "")}</span> <span class="pv-arg">${esc(cmd.Cell || "")}/${esc(cmd.Pad || "")}</span>: <span class="pv-val">${esc(cmd.ItemName || "")}</span> <span class="pv-arg">x${esc(cmd.Quantity || "1")} (${itemType})</span>`,
            isStmt: false, isBlank: false
          };
        }
        case "CmdQuestHunt":
          return {
            text: `${idxTxt}QuestHunt [${cmd.QID || 0}] ${cmd.Map || ""}: ${cmd.ItemName || ""} x${cmd.Quantity || ""}`,
            html: `${idxHtml}<span class="pv-verb-quest">QuestHunt [${esc(cmd.QID || 0)}]</span> <span class="pv-val">${esc(cmd.Map || "")}</span>: <span class="pv-arg">${esc(cmd.ItemName || "")} x${esc(cmd.Quantity || "")}</span>`,
            isStmt: false, isBlank: false
          };
        case "CmdAttack":
          return { text: `${idxTxt}Attack ${cmd.Monster || "*"}`, html: `${idxHtml}<span class="pv-verb-kill">Attack</span> <span class="pv-val">${esc(cmd.Monster || "*")}</span>`, isStmt: false, isBlank: false };
        case "CmdUseSkill":
          return { text: `${idxTxt}Skill [${cmd.Monster || "*"}] index: ${cmd.Index ?? ""}`, html: `${idxHtml}Skill <span class="pv-arg">[${esc(cmd.Monster || "*")}]</span> index: <span class="pv-val">${esc(cmd.Index ?? "")}</span>`, isStmt: false, isBlank: false };
        case "CmdSkillSet":
          return { text: `${idxTxt}Skill Set: ${cmd.Name || ""}`, html: `${idxHtml}Skill Set: <span class="pv-val">${esc(cmd.Name || "")}</span>`, isStmt: false, isBlank: false };
        case "CmdAcceptQuest": {
          const qid = cmd.Quest ? (cmd.Quest.QuestID ?? cmd.Quest.Id ?? "?") : "?";
          const prefix = cmd.ghostAccept ? "Ghost Accept: " : "Accept Quest: ";
          return { text: `${idxTxt}${prefix}${qid}`, html: `${idxHtml}<span class="pv-verb-quest">${esc(prefix)}</span><span class="pv-val">${esc(qid)}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdCompleteQuest": {
          const qid = cmd.Quest ? (cmd.Quest.QuestID ?? cmd.Quest.Id ?? "?") : "?";
          const tries = cmd.CompleteTry <= -1 ? "Max" : (cmd.CompleteTry ?? 1);
          return { text: `${idxTxt}Complete quest [${tries}x]: ${qid}`, html: `${idxHtml}<span class="pv-verb-quest">Complete quest [${esc(tries)}x]:</span> <span class="pv-val">${esc(qid)}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdAddQuestList":
          return { text: `${idxTxt}Add QuestList: ${cmd.Id ?? ""}`, html: `${idxHtml}<span class="pv-verb-quest">Add QuestList:</span> <span class="pv-val">${esc(cmd.Id ?? "")}</span>`, isStmt: false, isBlank: false };
        case "CmdRemoveQuestList":
          return { text: `${idxTxt}Remove QuestList: ${cmd.Id ?? ""}`, html: `${idxHtml}<span class="pv-verb-quest">Remove QuestList:</span> <span class="pv-val">${esc(cmd.Id ?? "")}</span>`, isStmt: false, isBlank: false };
        case "CmdInt": {
          const ops = ["Set", "Increase", "Decrease"];
          const op = ops[cmd.type] || "Set";
          return { text: `${idxTxt}${op} ${cmd.Int || ""}: ${cmd.Value ?? 0}`, html: `${idxHtml}${esc(op)} <span class="pv-arg">${esc(cmd.Int || "")}</span>: <span class="pv-val">${esc(cmd.Value ?? 0)}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdInt2":
          return { text: `${idxTxt}Variable ${cmd.IntKey || ""}: ${cmd.Value ?? ""}`, html: `${idxHtml}Variable ${esc(cmd.IntKey || "")}: <span class="pv-val">${esc(cmd.Value ?? "")}</span>`, isStmt: false, isBlank: false };
        case "CmdDelay":
          return { text: `${idxTxt}Delay: ${cmd.Delay ?? 0}`, html: `${idxHtml}Delay: <span class="pv-val">${esc(cmd.Delay ?? 0)}</span>`, isStmt: false, isBlank: false };
        case "CmdBotDelay":
          return { text: `${idxTxt}Bot delay: ${cmd.Delay ?? 0}`, html: `${idxHtml}Bot delay: <span class="pv-val">${esc(cmd.Delay ?? 0)}</span>`, isStmt: false, isBlank: false };
        case "CmdRestart":
          return { text: `${idxTxt}Restart bot`, html: `${idxHtml}Restart bot`, isStmt: false, isBlank: false };
        case "CmdStop":
          return { text: `${idxTxt}Stop bot`, html: `${idxHtml}Stop bot`, isStmt: false, isBlank: false };
        case "CmdIndex": {
          const modes = ["up", "down", "goto"];
          const mode = modes[cmd.Type] || "goto";
          const val = cmd.IndexString || cmd.Index || 0;
          return { text: `${idxTxt}Index ${mode}: ${val}`, html: `${idxHtml}Index ${esc(mode)}: <span class="pv-val">${esc(val)}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdPacket": {
          const target = (cmd.ForClient || cmd.Client) ? "To client" : "To server";
          const times = cmd.SpamTimes ?? 1;
          return {
            text: `${idxTxt}${target} [${times}x]: ${cmd.Packet || ""}`,
            html: `${idxHtml}${esc(target)} [${esc(times)}x]: <span class="pv-val">${esc(cmd.Packet || "")}</span>`,
            isStmt: false, isBlank: false
          };
        }
        case "CmdPacketDelay": {
          const target = cmd.Client ? "To client" : "To server";
          return {
            text: `${idxTxt}${target} (delay ${cmd.Delay ?? 0}): ${cmd.Packet || ""}`,
            html: `${idxHtml}${esc(target)} <span class="pv-arg">(${esc(cmd.Delay ?? 0)}ms)</span>: <span class="pv-val">${esc(cmd.Packet || "")}</span>`,
            isStmt: false, isBlank: false
          };
        }
        case "CmdLoad":
          return { text: `${idxTxt}Load Shop: ${cmd.ShopId ?? ""}`, html: `${idxHtml}Load Shop: <span class="pv-val">${esc(cmd.ShopId ?? "")}</span>`, isStmt: false, isBlank: false };
        case "CmdBuy": {
          const qty = cmd.Qty > 0 ? cmd.Qty : "Max";
          return { text: `${idxTxt}Buy [${qty}]: ${cmd.ItemName || cmd.ItemId || ""}`, html: `${idxHtml}Buy <span class="pv-arg">[${esc(qty)}]</span>: <span class="pv-val">${esc(cmd.ItemName || cmd.ItemId || "")}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdBuyFast": {
          const qty = cmd.Qty > 0 ? cmd.Qty : "Max";
          return { text: `${idxTxt}Buy fast [${qty}]: ${cmd.ItemName || ""}`, html: `${idxHtml}Buy fast <span class="pv-arg">[${esc(qty)}]</span>: <span class="pv-val">${esc(cmd.ItemName || "")}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdBankTransfer": {
          const dir = cmd.TransferFromBank ? "Bank -> Inv" : "Inv -> Bank";
          return { text: `${idxTxt}${dir}: ${cmd.ItemName || ""}`, html: `${idxHtml}${esc(dir)}: <span class="pv-val">${esc(cmd.ItemName || "")}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdBankSwap":
          return { text: `${idxTxt}Bank swap: ${cmd.BankItemName || ""} <-> ${cmd.InventoryItemName || ""}`, html: `${idxHtml}Bank swap: <span class="pv-val">${esc(cmd.BankItemName || "")}</span> &harr; <span class="pv-arg">${esc(cmd.InventoryItemName || "")}</span>`, isStmt: false, isBlank: false };
        case "CmdEquip":
          return { text: `${idxTxt}${cmd.Safe ? "Safe" : "Unsafe"} Equip: ${cmd.ItemName || ""}`, html: `${idxHtml}${cmd.Safe ? "Safe" : "Unsafe"} Equip: <span class="pv-val">${esc(cmd.ItemName || "")}</span>`, isStmt: false, isBlank: false };
        case "CmdGetDrop":
          return { text: `${idxTxt}Get drop: ${cmd.ItemName || ""}`, html: `${idxHtml}Get drop: <span class="pv-val">${esc(cmd.ItemName || "")}</span>`, isStmt: false, isBlank: false };
        case "CmdSell":
          return { text: `${idxTxt}Sell: ${cmd.ItemName || ""} x${cmd.Qty || "1"}`, html: `${idxHtml}Sell: <span class="pv-val">${esc(cmd.ItemName || "")}</span> <span class="pv-arg">x${esc(cmd.Qty || "1")}</span>`, isStmt: false, isBlank: false };
        case "CmdMapItem":
          return { text: `${idxTxt}Get map item: ${cmd.ItemId ?? ""}`, html: `${idxHtml}Get map item: <span class="pv-val">${esc(cmd.ItemId ?? "")}</span>`, isStmt: false, isBlank: false };
        case "CmdSpecialHandler": {
          const modes = ["Start", "Stop", "Switch"];
          return { text: `${idxTxt}Special ${modes[cmd.Mode] || "Start"}: ${cmd.Zone || ""}`, html: `${idxHtml}Special ${esc(modes[cmd.Mode] || "Start")}: <span class="pv-val">${esc(cmd.Zone || "")}</span>`, isStmt: false, isBlank: false };
        }
        case "CmdTauntcycle": {
          const m = cmd.type === 1 ? "Stop" : "Start";
          return { text: `${idxTxt}${m} Tauntcycle: ${cmd.cycle ?? 2}T [${cmd.target || "*"}] ${cmd.second ?? 14}s`, html: `${idxHtml}${esc(m)} Tauntcycle: <span class="pv-val">${esc(cmd.cycle ?? 2)}T [${esc(cmd.target || "*")}]</span> <span class="pv-arg">${esc(cmd.second ?? 14)}s</span>`, isStmt: false, isBlank: false };
        }
        case "CmdToggleProvoke": {
          const label = cmd.Type === 0 ? "Provoke Off" : cmd.Type === 1 ? "Provoke On" : "Provoke Toggle";
          return { text: `${idxTxt}${label}`, html: `${idxHtml}${esc(label)}`, isStmt: false, isBlank: false };
        }
        case "CmdLog":
          return { text: `${idxTxt}Log: ${cmd.Text || ""}`, html: `${idxHtml}Log: <span class="pv-arg">${esc(cmd.Text || "")}</span>`, isStmt: false, isBlank: false };
        default: {
          const summary = Object.entries(cmd)
            .filter(([k]) => k !== "$type")
            .slice(0, 3)
            .map(([k, v]) => `${k}=${typeof v === "object" ? "{...}" : v}`)
            .join(" ");
          return {
            text: `${idxTxt}${cls}${summary ? `: ${summary}` : ""}`,
            html: `${idxHtml}${esc(cls)}${summary ? `: <span class="pv-arg">${esc(summary)}</span>` : ""}`,
            isStmt: false, isBlank: false
          };
        }
      }
    };

    const getCmdList = () =>
      lastParsedObj && lastParsedObj.Commands && Array.isArray(lastParsedObj.Commands.$values)
        ? lastParsedObj.Commands.$values
        : [];

    const setSimButtons = (enabled) => {
      if (simToggleBtn) simToggleBtn.disabled = !enabled;
      if (simStepBtn) simStepBtn.disabled = !enabled;
      if (simResetBtn) simResetBtn.disabled = !enabled;
    };

    const setSimStatus = (prefix, message) => {
      if (!simStatusEl) return;
      if (!message) {
        simStatusEl.hidden = true;
        simStatusEl.innerHTML = "";
        return;
      }
      simStatusEl.hidden = false;
      simStatusEl.innerHTML = prefix ? `<strong>${esc(prefix)}</strong>${esc(message)}` : esc(message);
    };

    const stopSim = () => {
      simRunning = false;
      clearInterval(simTimer);
      simTimer = null;
      if (simToggleBtn) {
        simToggleBtn.textContent = "Start";
        simToggleBtn.classList.add("sim-btn-start");
        simToggleBtn.classList.remove("sim-btn-stop");
      }
    };

    const resetSim = () => {
      stopSim();
      simIndex = -1;
      simVars = {};
      setSimStatus("", "");
      if (previewList) {
        previewList.querySelectorAll(".pv-row.pv-active").forEach((el) => el.classList.remove("pv-active"));
      }
    };

    const resolveSimText = (val) => {
      if (val === null || val === undefined) return "";
      return String(val).replace(/\[([^\]]+)\]/g, (m, key) =>
        Object.prototype.hasOwnProperty.call(simVars, key) ? simVars[key] : m
      );
    };

    const describeAction = (cmd) => {
      if (!cmd || typeof cmd !== "object") return { text: "Invalid command entry — skipped.", next: null };
      const cls = shortClass(cmd["$type"]);
      const isStmt = Boolean(cmd.Tag && cmd.Text && !["CmdBlank", "CmdBlank2", "CmdBlank3", "CmdLog", "CmdChange"].includes(cls));
      if (isStmt) {
        const v1 = resolveSimText(cmd.Value1 || "");
        const v2 = resolveSimText(cmd.Value2 || "");
        return {
          text: `Checking condition: ${cmd.Text} "${v1}"${v2 ? ` (${v2})` : ""} -> assuming TRUE, running next line.`,
          next: null
        };
      }
      switch (cls) {
        case "CmdBlank": return { text: "Blank spacer line (no action).", next: null };
        case "CmdBlank2": return { text: `Comment: ${cmd.Text || "(empty)"}`, next: null };
        case "CmdBlank3": return { text: cmd.DisabledCommandJson ? "Disabled command (skipped)." : `Note: ${cmd.Text || "(empty)"}`, next: null };
        case "CmdLabel": return { text: `Reached label [${String(cmd.Name || "").toUpperCase()}].`, next: null };
        case "CmdGotoLabel": {
          const target = String(cmd.Label || "");
          const cmds = getCmdList();
          const found = cmds.findIndex((c) => c && shortClass(c["$type"]) === "CmdLabel" && String(c.Name || "").toLowerCase() === target.toLowerCase());
          return found >= 0
            ? { text: `Jumping to label [${target.toUpperCase()}] (line [${found}]).`, next: found }
            : { text: `Goto label [${target.toUpperCase()}] — label not found, continuing.`, next: null };
        }
        case "CmdJoin":
          return { text: `Joining map "${resolveSimText(cmd.Map)}" at cell "${resolveSimText(cmd.Cell || "Enter")}", pad "${resolveSimText(cmd.Pad || "Spawn")}".`, next: null };
        case "CmdMoveToCell":
          return { text: `Moving to cell "${resolveSimText(cmd.Cell)}", pad "${resolveSimText(cmd.Pad)}".`, next: null };
        case "CmdMoveToCell2":
          return { text: cmd.stop ? "Stopping smart cell jump." : `Searching cells for monster "${resolveSimText(cmd.target || "*")}".`, next: null };
        case "CmdTravel":
          return { text: `Traveling to map "${resolveSimText(cmd.Map)}" (${resolveSimText(cmd.Cell || "")}/${resolveSimText(cmd.Pad || "")}).`, next: null };
        case "CmdKill":
          return { text: `Fighting and killing monster "${resolveSimText(cmd.Monster || "*")}".`, next: null };
        case "CmdKillFor":
          return { text: `Killing "${resolveSimText(cmd.Monster || "*")}" until "${resolveSimText(cmd.ItemName)}" reaches ${resolveSimText(cmd.Quantity || "1")} (${cmd.ItemType === 1 ? "temp" : "inventory"}).`, next: null };
        case "CmdShortHunt":
          return { text: `Going to "${resolveSimText(cmd.Map)}" (${resolveSimText(cmd.Cell)}/${resolveSimText(cmd.Pad)}) and hunting "${resolveSimText(cmd.Monster || "*")}" for ${resolveSimText(cmd.Quantity || "1")}x "${resolveSimText(cmd.ItemName)}".`, next: null };
        case "CmdQuestHunt":
          return { text: `Quest hunting [${cmd.QID || 0}] in "${resolveSimText(cmd.Map)}" for "${resolveSimText(cmd.ItemName)}".`, next: null };
        case "CmdAttack":
          return { text: `Attacking "${resolveSimText(cmd.Monster || "*")}".`, next: null };
        case "CmdUseSkill":
          return { text: `Casting skill index ${cmd.Index} on "${resolveSimText(cmd.Monster || "*")}".`, next: null };
        case "CmdSkillSet":
          return { text: `Switching active skill set to "${cmd.Name || ""}".`, next: null };
        case "CmdRest":
          return { text: cmd.Full ? "Resting until HP and MP are 100%." : "Resting briefly.", next: null };
        case "CmdAcceptQuest":
          return { text: `${cmd.ghostAccept ? "Ghost-accepting" : "Accepting"} quest ID ${cmd.Quest ? (cmd.Quest.QuestID ?? cmd.Quest.Id ?? "?") : "?"}.`, next: null };
        case "CmdCompleteQuest":
          return { text: `Turning in quest ID ${cmd.Quest ? (cmd.Quest.QuestID ?? cmd.Quest.Id ?? "?") : "?"} (${cmd.CompleteTry <= -1 ? "max" : cmd.CompleteTry ?? 1}x).`, next: null };
        case "CmdAddQuestList":
          return { text: `Adding quest ${cmd.Id} to auto-quest list.`, next: null };
        case "CmdRemoveQuestList":
          return { text: `Removing quest ${cmd.Id} from auto-quest list.`, next: null };
        case "CmdLoad":
          return { text: `Loading shop ID ${cmd.ShopId}.`, next: null };
        case "CmdBuy":
        case "CmdBuyFast":
          return { text: `Buying ${cmd.Qty > 0 ? cmd.Qty : "max"}x "${resolveSimText(cmd.ItemName || cmd.ItemId)}".`, next: null };
        case "CmdBankTransfer":
          return { text: `${cmd.TransferFromBank ? "Withdrawing from bank" : "Depositing to bank"}: "${resolveSimText(cmd.ItemName)}".`, next: null };
        case "CmdBankSwap":
          return { text: `Swapping bank "${resolveSimText(cmd.BankItemName)}" with inv "${resolveSimText(cmd.InventoryItemName)}".`, next: null };
        case "CmdEquip":
          return { text: `Equipping "${resolveSimText(cmd.ItemName)}" (${cmd.Safe ? "safe" : "unsafe"}).`, next: null };
        case "CmdGetDrop":
          return { text: `Picking up drop "${resolveSimText(cmd.ItemName)}".`, next: null };
        case "CmdSell":
          return { text: `Selling ${resolveSimText(cmd.Qty || "1")}x "${resolveSimText(cmd.ItemName)}".`, next: null };
        case "CmdMapItem":
          return { text: `Picking up map item ID ${cmd.ItemId}.`, next: null };
        case "CmdInt": {
          const k = cmd.Int || "var";
          const cur = parseInt(simVars[k] ?? "0", 10) || 0;
          const v = parseInt(cmd.Value ?? 0, 10) || 0;
          const out = cmd.type === 1 ? cur + v : cmd.type === 2 ? cur - v : v;
          simVars[k] = String(out);
          return { text: `Integer [${k}] updated to ${out}.`, next: null };
        }
        case "CmdInt2": {
          const k = cmd.IntKey || "var";
          const val = resolveSimText(cmd.Value ?? "");
          simVars[k] = val;
          return { text: `Set variable [${k}] = "${val}".`, next: null };
        }
        case "CmdDelay":
          return { text: `Waiting ${cmd.Delay ?? 0}ms before next step.`, next: null };
        case "CmdBotDelay":
          return { text: `Changing bot command delay to ${cmd.Delay ?? 0}ms.`, next: null };
        case "CmdPacket":
          return { text: `Sending packet ${(cmd.ForClient || cmd.Client) ? "to client" : "to server"} (${cmd.SpamTimes ?? 1}x): ${resolveSimText(cmd.Packet || "").slice(0, 64)}.`, next: null };
        case "CmdPacketDelay":
          return { text: `Waiting ${cmd.Delay ?? 0}ms, then sending packet ${cmd.Client ? "to client" : "to server"}.`, next: null };
        case "CmdLog":
          return { text: `Logging: "${resolveSimText(cmd.Text || "")}".`, next: null };
        case "CmdSpecialHandler":
          return { text: `Special handler (${["Start", "Stop", "Switch"][cmd.Mode] || "Start"}): ${cmd.Zone || ""}.`, next: null };
        case "CmdTauntcycle":
          return { text: cmd.type === 1 ? "Stopping Loop Taunt cycle." : `Starting Loop Taunt (${cmd.cycle ?? 2}T every ${cmd.second ?? 14}s on ${cmd.target || "*"}).`, next: null };
        case "CmdToggleProvoke":
          return { text: cmd.Type === 0 ? "Turning Provoke OFF." : cmd.Type === 1 ? "Turning Provoke ON." : "Toggling Provoke.", next: null };
        case "CmdIndex": {
          const n = parseInt(cmd.IndexString || cmd.Index || 0, 10) || 0;
          const cmds = getCmdList();
          if (cmd.Type === 2 && n >= 0 && n < cmds.length) return { text: `Jumping directly to index [${n}].`, next: n };
          return { text: `Adjusting index (${["up", "down", "goto"][cmd.Type] || "goto"} ${n}).`, next: null };
        }
        case "CmdRestart":
          return { text: "Restarting bot from line [0].", next: 0 };
        case "CmdStop":
          return { text: "Bot stopped by CmdStop.", stop: true, next: null };
        default:
          return { text: `Running ${cls}.`, next: null };
      }
    };

    const stepSim = () => {
      const cmds = getCmdList();
      if (!cmds.length) return;
      if (simIndex < 0) {
        simIndex = 0;
      } else if (simIndex >= cmds.length) {
        simIndex = 0;
      }
      const current = simIndex;
      const info = describeAction(cmds[current]);
      setSimStatus(`[${current}]`, info.text);

      if (previewList) {
        previewList.querySelectorAll(".pv-row.pv-active").forEach((el) => el.classList.remove("pv-active"));
        const activeEl = previewList.querySelector(`.pv-row[data-idx="${current}"]`);
        if (activeEl) {
          activeEl.classList.add("pv-active");
          activeEl.scrollIntoView({ block: "nearest" });
        }
      }

      if (info.stop) {
        stopSim();
        simIndex = 0;
        return;
      }
      simIndex = typeof info.next === "number" ? info.next : (current + 1) % cmds.length;
    };

    const toggleSim = () => {
      if (simRunning) {
        stopSim();
        setSimStatus("Paused", "Simulation paused.");
        return;
      }
      if (!getCmdList().length) return;
      simRunning = true;
      if (simToggleBtn) {
        simToggleBtn.textContent = "Stop";
        simToggleBtn.classList.remove("sim-btn-start");
        simToggleBtn.classList.add("sim-btn-stop");
      }
      stepSim();
      simTimer = setInterval(stepSim, 950);
    };

    const renderPreview = (obj) => {
      if (!previewList || !previewMeta) return;
      const cmds = obj && obj.Commands && Array.isArray(obj.Commands.$values) ? obj.Commands.$values : null;
      if (!cmds || !cmds.length) {
        setSimButtons(false);
        previewMeta.textContent = "0 commands";
        previewList.innerHTML = `<p class="preview-empty">No <code>Commands.$values</code> array found in this JSON.</p>`;
        return;
      }
      setSimButtons(true);
      const q = previewFilter ? previewFilter.value.trim().toLowerCase() : "";
      let prevStmt = false;
      const rows = [];
      for (let i = 0; i < cmds.length; i++) {
        const res = formatCmdHtml(cmds[i], i, prevStmt);
        prevStmt = res.isStmt;
        if (q && !res.text.toLowerCase().includes(q)) continue;
        if (res.isBlank) {
          rows.push(`<div class="pv-row pv-blank" data-idx="${i}" aria-hidden="true"></div>`);
        } else {
          rows.push(`<div class="pv-row" data-idx="${i}">${res.html}</div>`);
        }
      }
      previewMeta.textContent = q ? `${rows.length} / ${cmds.length} commands` : `${cmds.length} commands`;
      previewList.innerHTML = rows.length
        ? rows.join("")
        : `<p class="preview-empty">No commands match "${esc(q)}".</p>`;
    };

    const runValidation = () => {
      if (!valInput || !valOut) return;
      const raw = valInput.value.trim();
      if (!raw) {
        lastParsedObj = null;
        if (previewMeta) previewMeta.textContent = "0 commands";
        if (previewList) previewList.innerHTML = `<p class="preview-empty">Upload or paste a <code>.gbot</code> file to see its commands rendered here.</p>`;
        valOut.hidden = false;
        valOut.className = "validator-result err";
        valOut.innerHTML = "<strong>Upload a .gbot file or paste JSON first.</strong>";
        return;
      }
      const res = validateGbotJson(raw);
      resetSim();
      try {
        lastParsedObj = JSON.parse(raw);
        renderPreview(lastParsedObj);
        if (dlGbotBtn) dlGbotBtn.disabled = !res.ok;
      } catch {
        lastParsedObj = null;
        setSimButtons(false);
        if (dlGbotBtn) dlGbotBtn.disabled = true;
        if (previewMeta) previewMeta.textContent = "Invalid JSON";
        if (previewList) previewList.innerHTML = `<p class="preview-empty" style="color:#f2687e;">Fix the JSON syntax error to preview commands.</p>`;
      }
      valOut.hidden = false;
      valOut.className = `validator-result ${res.ok ? "ok" : "err"}`;
      const verdict = res.ok ? "VALID" : "NOT VALID";
      const meta = res.ok
        ? `${res.commandCount} commands checked${res.warnings.length ? ` · ${res.warnings.length} warning(s)` : ""}`
        : `${res.errors.length} error(s)${res.warnings.length ? ` · ${res.warnings.length} warning(s)` : ""}`;
      let html = `<div class="verdict-row"><span class="verdict-title">${verdict}</span><span class="verdict-meta">${esc(meta)}</span></div>`;
      if (res.errors.length) {
        html += `<ul>${res.errors.map((e) => `<li style="color:#fecdd3;">${esc(e)}</li>`).join("")}</ul>`;
      }
      if (res.warnings.length) {
        html += `<ul>${res.warnings.map((w) => `<li style="color:#f9b949;">Warning: ${esc(w)}</li>`).join("")}</ul>`;
      }
      valOut.innerHTML = html;
    };

    const loadFile = (file) => {
      if (!file || !valInput) return;
      const reader = new FileReader();
      reader.onload = () => {
        valInput.value = String(reader.result || "");
        if (fileNameEl) {
          fileNameEl.textContent = file.name;
          fileNameEl.hidden = false;
        }
        runValidation();
      };
      reader.onerror = () => toast("Failed to read file");
      reader.readAsText(file);
    };

    if (openBtn && modal) {
      openBtn.addEventListener("click", () => modal.showModal());
    }
    if (closeBtn && modal) {
      closeBtn.addEventListener("click", () => {
        stopSim();
        modal.close();
      });
    }
    if (modal) {
      modal.addEventListener("click", (e) => {
        if (e.target === modal) {
          stopSim();
          modal.close();
        }
      });
      modal.addEventListener("close", stopSim);
    }

    if (simToggleBtn) simToggleBtn.addEventListener("click", toggleSim);
    if (simStepBtn) simStepBtn.addEventListener("click", () => {
      stopSim();
      stepSim();
    });
    if (simResetBtn) simResetBtn.addEventListener("click", resetSim);

    if (previewFilter) {
      previewFilter.addEventListener("input", () => {
        if (lastParsedObj) renderPreview(lastParsedObj);
      });
    }

    if (valInput) {
      let debounce = null;
      valInput.addEventListener("input", () => {
        clearTimeout(debounce);
        debounce = setTimeout(() => {
          const raw = valInput.value.trim();
          if (!raw) {
            lastParsedObj = null;
            resetSim();
            setSimButtons(false);
            if (dlGbotBtn) dlGbotBtn.disabled = true;
            if (previewMeta) previewMeta.textContent = "0 commands";
            if (previewList) previewList.innerHTML = `<p class="preview-empty">Upload or paste a <code>.gbot</code> file to see its commands rendered here.</p>`;
            if (valOut) {
              valOut.hidden = true;
              valOut.innerHTML = "";
            }
            return;
          }
          runValidation();
        }, 200);
      });
    }

    if (fileInput) {
      fileInput.addEventListener("change", () => {
        if (fileInput.files && fileInput.files[0]) loadFile(fileInput.files[0]);
      });
    }

    if (dropzone) {
      ["dragenter", "dragover"].forEach((evt) => {
        dropzone.addEventListener(evt, (e) => {
          e.preventDefault();
          dropzone.classList.add("dragover");
        });
      });
      ["dragleave", "drop"].forEach((evt) => {
        dropzone.addEventListener(evt, (e) => {
          e.preventDefault();
          dropzone.classList.remove("dragover");
        });
      });
      dropzone.addEventListener("drop", (e) => {
        const file = e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files[0];
        if (file) loadFile(file);
      });
    }

    if (dlGbotBtn && valInput) {
      dlGbotBtn.addEventListener("click", () => {
        const raw = valInput.value.trim();
        if (!raw) return;
        let out = raw;
        try {
          out = JSON.stringify(JSON.parse(raw), null, 2);
        } catch {
          return;
        }
        const uploadedName = fileNameEl && !fileNameEl.hidden ? fileNameEl.textContent.trim() : "";
        const fname = uploadedName && uploadedName.toLowerCase().endsWith(".gbot")
          ? uploadedName
          : "bot.gbot";
        const blob = new Blob([out], { type: "application/json;charset=utf-8" });
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = fname;
        document.body.appendChild(a);
        a.click();
        a.remove();
        URL.revokeObjectURL(url);
        toast(`Downloaded ${fname}`);
      });
    }

    if (clearBtn && valInput && valOut) {
      clearBtn.addEventListener("click", () => {
        valInput.value = "";
        lastParsedObj = null;
        resetSim();
        setSimButtons(false);
        if (dlGbotBtn) dlGbotBtn.disabled = true;
        if (fileInput) fileInput.value = "";
        if (fileNameEl) fileNameEl.hidden = true;
        if (previewFilter) previewFilter.value = "";
        if (previewMeta) previewMeta.textContent = "0 commands";
        if (previewList) previewList.innerHTML = `<p class="preview-empty">Upload or paste a <code>.gbot</code> file to see its commands rendered here.</p>`;
        valOut.hidden = true;
        valOut.innerHTML = "";
      });
    }

    if (valBtn) {
      valBtn.addEventListener("click", runValidation);
    }
  }

  async function init() {
    wireStaticControls();
    try {
      const dataUrl = document.body.getAttribute("data-data-url") || "../gbot-data.json";
      const res = await fetch(dataUrl);
      DATA = await res.json();
      knownTypes = new Set(DATA.commands.map((c) => c.dollarType));
      renderStats();
      renderConfigTable();
      renderEnums();
      renderCategoryPills();
      renderTagPills();
      renderCommands();
    } catch (err) {
      const grid = document.getElementById("cmd-grid");
      if (grid) {
        grid.innerHTML = `<p style="color:var(--accent-red);">Failed to load <code>./gbot-data.json</code>. Serve <code>docs/</code> over HTTP (e.g. GitHub Pages or local static server). Error: ${esc(err.message)}</p>`;
      }
    }
  }

  document.addEventListener("DOMContentLoaded", init);
})();
