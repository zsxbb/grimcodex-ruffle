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
          warnings.push(`Commands[${i}] uses unknown "$type": "${cmd["$type"]}".`);
        }
        if (t === "Grimoire.Botting.Commands.Misc.CmdLabel, Grimoire" && cmd.Name) {
          labels.add(cmd.Name);
        }
        if (t === "Grimoire.Botting.Commands.Misc.CmdGotoLabel, Grimoire" && cmd.Label) {
          gotos.push({ idx: i, label: cmd.Label });
        }
        if (cmd.Quest && "Id" in cmd.Quest && !("QuestID" in cmd.Quest)) {
          errors.push(`Commands[${i}].Quest uses "Id" — Grimoire expects "QuestID" (integer)!`);
        }
        if ("ItemType" in cmd && typeof cmd.ItemType !== "number") {
          errors.push(`Commands[${i}].ItemType should be an integer (0 = Items, 1 = TempItems), got ${JSON.stringify(cmd.ItemType)}.`);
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

    const handleCopyFullSpec = async () => {
      if (!SPEC_MD) {
        try {
          const res = await fetch("../gbot-spec.md");
          SPEC_MD = await res.text();
        } catch {
          toast("Failed to load gbot-spec.md");
          return;
        }
      }
      copyText(SPEC_MD, "Copied full AI spec (.md)!");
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
    const valBtn = document.getElementById("run-validate");
    const valInput = document.getElementById("validator-input");
    const valSampleBtn = document.getElementById("load-sample");
    const valOut = document.getElementById("validator-result");

    const runValidation = () => {
      if (!valInput || !valOut) return;
      const raw = valInput.value.trim();
      if (!raw) {
        valOut.hidden = false;
        valOut.className = "validator-result err";
        valOut.innerHTML = "<strong>Upload a .gbot file or paste JSON first.</strong>";
        return;
      }
      const res = validateGbotJson(raw);
      valOut.hidden = false;
      valOut.className = `validator-result ${res.ok ? "ok" : "err"}`;
      let html = res.ok
        ? `<strong>Valid .gbot structure</strong> (${res.commandCount} commands checked${res.warnings.length ? `, ${res.warnings.length} warning(s)` : ""}).`
        : `<strong>Found ${res.errors.length} error(s)</strong>${res.warnings.length ? ` and ${res.warnings.length} warning(s)` : ""}.`;
      if (res.errors.length) {
        html += `<ul>${res.errors.map((e) => `<li style="color:#f2687e;">${esc(e)}</li>`).join("")}</ul>`;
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
      closeBtn.addEventListener("click", () => modal.close());
    }
    if (modal) {
      modal.addEventListener("click", (e) => {
        if (e.target === modal) modal.close();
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

    if (valSampleBtn && valInput) {
      valSampleBtn.addEventListener("click", () => {
        const ex = document.getElementById("example-minimal");
        if (ex) {
          valInput.value = ex.textContent.trim();
          if (fileNameEl) fileNameEl.hidden = true;
          runValidation();
        }
      });
    }

    if (clearBtn && valInput && valOut) {
      clearBtn.addEventListener("click", () => {
        valInput.value = "";
        if (fileInput) fileInput.value = "";
        if (fileNameEl) fileNameEl.hidden = true;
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
      const res = await fetch("../gbot-data.json");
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
