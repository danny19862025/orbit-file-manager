/* Orbit site script. No libraries. */
(() => {
"use strict";
// Pages in language folders share this script, so screenshot paths start from the site root.
const ROOT = new URL("..", document.currentScript.src).href;
const REDUCED = matchMedia("(prefers-reduced-motion: reduce)").matches;
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));

/* ---------- icons (one line set, 1.5 stroke) ---------- */
const P = {
  folder: '<path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z"/>',
  code: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6M10 13l-2 2 2 2M14 17l2-2-2-2"/>',
  doc: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6M16 13H8M16 17H8M10 9H8"/>',
  image: '<rect x="3" y="3" width="18" height="18" rx="2"/><circle cx="9" cy="9" r="2"/><path d="m21 15-3.09-3.09a2 2 0 0 0-2.82 0L6 21"/>',
  archive: '<rect x="2" y="3" width="20" height="5" rx="1"/><path d="M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8M10 12h4"/>',
  lock: '<rect x="3" y="11" width="18" height="11" rx="2"/><path d="M7 11V7a5 5 0 0 1 10 0v4"/>',
  grid: '<rect x="3" y="3" width="7" height="7" rx="1"/><rect x="14" y="3" width="7" height="7" rx="1"/><rect x="14" y="14" width="7" height="7" rx="1"/><rect x="3" y="14" width="7" height="7" rx="1"/>',
  details: '<path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/>',
  columns: '<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M9 3v18M15 3v18"/>',
  tree: '<path d="M21 12h-8M21 6H8M21 18h-8M3 6v4c0 1.1.9 2 2 2h3M3 10v6c0 1.1.9 2 2 2h3"/>',
  split: '<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M12 3v18"/>',
  eye: '<path d="M2.06 12.35a1 1 0 0 1 0-.7 10.75 10.75 0 0 1 19.88 0 1 1 0 0 1 0 .7 10.75 10.75 0 0 1-19.88 0"/><circle cx="12" cy="12" r="3"/>',
  search: '<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>',
  x: '<path d="M18 6 6 18M6 6l12 12"/>',
  plus: '<path d="M5 12h14M12 5v14"/>',
  trash: '<path d="M3 6h18M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>',
  right: '<path d="m9 18 6-6-6-6"/>',
  down: '<path d="m6 9 6 6 6-6"/>',
  inbox: '<path d="M22 12h-6l-2 3h-4l-2-3H2"/><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>',
  check: '<path d="M20 6 9 17l-5-5"/>',
  copy: '<rect x="8" y="8" width="14" height="14" rx="2"/><path d="M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2"/>'
};
const ic = (n) => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${P[n] || P.doc}</svg>`;

/* ---------- lamp: cool → warm → off ---------- */
const lamp = $("#lamp"), lampLabel = $("#lampLabel");
const LAMP = [
  { flare: false, out: false, say: tr("Stage light: cool. Press to warm it.") },
  { flare: true, out: false, say: tr("Stage light: warm. Press to switch it off.") },
  { flare: false, out: true, say: tr("Stage light: off. Press to switch it on.") }
];
let lampAt = 0;
lamp.addEventListener("click", () => {
  lampAt = (lampAt + 1) % LAMP.length;
  const st = LAMP[lampAt];
  document.body.classList.toggle("flare", st.flare);
  document.body.classList.toggle("out", st.out);
  lamp.setAttribute("aria-pressed", String(!st.out));
  lampLabel.textContent = st.say;
});

/* ---------- wordmark sweep, only while on screen ---------- */
const hero = $("#hero");
if (!REDUCED) {
  new IntersectionObserver((es) => { for (const e of es) hero.classList.toggle("sweeping", e.isIntersecting); }, { threshold: 0 }).observe(hero);
}

/* ---------- stage exit: --out runs 0 → 1 across the pin ---------- */
(() => {
  const pin = $(".stage-pin"), stage = $("#stage"), bar = $("#top"), spot = $(".spotlight");
  if (!REDUCED) {
    const h = $("#wordmark");
    const word = h.textContent.trim();
    h.textContent = "";
    const sr = document.createElement("span");
    sr.className = "sr"; sr.textContent = word; h.appendChild(sr);
    const n = word.length;
    [...word].forEach((c, i) => {
      const s = document.createElement("span");
      const d = i - (n - 1) / 2;
      s.className = "ch"; s.textContent = c; s.setAttribute("aria-hidden", "true");
      s.style.setProperty("--d", d);
      s.style.setProperty("--da", Math.abs(d));
      s.style.setProperty("--s", i % 2 ? 1 : -1);
      h.appendChild(s);
    });
  }
  let queued = false;
  const paint = () => {
    queued = false;
    const D = Math.max(1, pin.offsetHeight - innerHeight);
    bar.classList.toggle("past", scrollY > D * 0.95);
    if (REDUCED) return;
    const o = Math.min(1, Math.max(0, scrollY / (D * 0.9)));
    const v = o.toFixed(3);
    stage.style.setProperty("--out", v);
    bar.style.setProperty("--out", v);
    spot.style.setProperty("--out", v);
    stage.classList.toggle("gone", o > 0.6);
    hero.classList.toggle("leaving", o > 0.02);
    bar.classList.toggle("lampgone", o > 0.75);
  };
  const req = () => { if (!queued) { queued = true; requestAnimationFrame(paint); } };
  addEventListener("scroll", req, { passive: true });
  addEventListener("resize", req);
  paint();
})();

/* ---------- reveal on scroll ---------- */
(() => {
  const els = $$(".rv");
  if (REDUCED || !("IntersectionObserver" in window)) { els.forEach((e) => e.classList.add("in")); return; }
  const io = new IntersectionObserver((es) => {
    for (const e of es) if (e.isIntersecting) { e.target.classList.add("in"); io.unobserve(e.target); }
  }, { rootMargin: "0px 0px -8% 0px", threshold: 0.08 });
  els.forEach((e) => io.observe(e));
})();

/* ---------- tab helpers ---------- */
function tabs(buttons, attr, onPick) {
  buttons.forEach((b) => b.addEventListener("click", () => {
    buttons.forEach((x) => x.setAttribute("aria-selected", String(x === b)));
    onPick(b.dataset[attr]);
  }));
}
tabs($$("[data-qi]"), "qi", (v) => $$("[data-qi-panel]").forEach((p) => { p.hidden = p.dataset.qiPanel !== v; }));
tabs($$("#instTabs [data-os]"), "os", (v) => $$("[data-os-panel]").forEach((p) => {
  p.hidden = p.dataset.osPanel !== v;
  p.classList.add("in");
}));
tabs($$("#distroTabs [data-distro]"), "distro", (v) => $$("[data-distro-panel]").forEach((p) => { p.hidden = p.dataset.distroPanel !== v; }));
tabs($$("#featFilter [data-f]"), "f", (v) => $$(".feat").forEach((c) => { c.hidden = v !== "all" && c.dataset.cat !== v; }));

/* ---------- copy buttons ---------- */
document.addEventListener("click", async (e) => {
  const b = e.target.closest("[data-copy]");
  if (!b) return;
  try { await navigator.clipboard.writeText(b.dataset.copy); } catch { return; }
  b.textContent = tr("Copied");
  setTimeout(() => { b.textContent = tr("Copy"); }, 1600);
});

/* ---------- screenshot gallery ---------- */
(() => {
  const SHOTS = [
    { id: "details", label: tr("Details"), note: tr("Details view with sortable columns for name, kind, modified date and size.") },
    { id: "columns", label: tr("Columns"), note: tr("Columns view: each folder opens in a new column to the right.") },
    { id: "tree", label: tr("Tree"), note: tr("Tree view expands folders in place.") },
    { id: "split", label: tr("Split pane"), note: tr("Two folders side by side. Ctrl+\\ toggles the split.") },
    { id: "preview", label: tr("Quick preview"), note: tr("Space opens a preview of the selected file without leaving the window.") },
    { id: "archive", label: tr("Archives"), note: tr("Archives open like folders under arc: paths.") },
    { id: "photos", label: tr("Photos"), note: tr("Large thumbnails for picture folders.") },
    { id: "disk-space", label: tr("Disk space"), note: tr("The bubble map sizes every folder and file by what it takes up on disk.") },
    { id: "convert", label: tr("Convert"), note: tr("Local conversion with output size estimates before anything is written.") },
    { id: "lock", label: tr("Locked folder"), note: tr("Locking a folder into a single .orbitlock vault.") },
    { id: "linux-grid", label: tr("Linux"), note: tr("The Avalonia build on a Linux desktop.") },
    { id: "settings-appearance", label: tr("Settings"), note: tr("Appearance settings: themes, transparency and icon packs.") }
  ];
  const wrap = $("#galTabs"), img = $("#galImg"), note = $("#galNote");
  wrap.innerHTML = SHOTS.map((s, i) => `<button type="button" role="tab" aria-selected="${i === 0}" data-shot="${s.id}">${esc(s.label)}</button>`).join("");
  const show = (id) => {
    const s = SHOTS.find((x) => x.id === id);
    note.textContent = s.note;
    const apply = () => { img.src = `${ROOT}screenshots/${s.id}.png`; img.alt = tr("Orbit screenshot: {note}").replace("{note}", s.note); img.removeAttribute("width"); img.removeAttribute("height"); };
    if (REDUCED) { apply(); return; }
    img.classList.add("swap");
    setTimeout(() => { apply(); img.onload = () => img.classList.remove("swap"); }, 200);
  };
  tabs($$("button", wrap), "shot", show);
  note.textContent = SHOTS[0].note;
  img.alt = tr("Orbit screenshot: {note}").replace("{note}", SHOTS[0].note);
})();

/* ============================================================
   Window simulator
   ============================================================ */
const THEMES = [
  { id: "catppuccin-mocha", name: "Catppuccin Mocha", bg: "#1E1E2E", side: "#181825", surf: "#313244", bd: "rgba(205,214,244,.10)", tx: "#CDD6F4", mu: "#A6ADC8", ac: "#CBA6F7", acs: "rgba(203,166,247,.16)" },
  { id: "tokyo-night", name: "Tokyo Night", bg: "#1A1B26", side: "#16161E", surf: "#292E42", bd: "rgba(192,202,245,.10)", tx: "#C0CAF5", mu: "#A9B1D6", ac: "#7AA2F7", acs: "rgba(122,162,247,.16)" },
  { id: "gruvbox-dark", name: "Gruvbox Dark", bg: "#282828", side: "#1D2021", surf: "#3C3836", bd: "rgba(235,219,178,.10)", tx: "#EBDBB2", mu: "#BDAE93", ac: "#FE8019", acs: "rgba(254,128,25,.16)" },
  { id: "nord", name: "Nord", bg: "#2E3440", side: "#292E39", surf: "#3B4252", bd: "rgba(236,239,244,.10)", tx: "#ECEFF4", mu: "#A3ADBF", ac: "#88C0D0", acs: "rgba(136,192,208,.16)" },
  { id: "rose-pine", name: "Rosé Pine", bg: "#191724", side: "#1F1D2E", surf: "#26233A", bd: "rgba(224,222,244,.10)", tx: "#E0DEF4", mu: "#908CAA", ac: "#EBBCBA", acs: "rgba(235,188,186,.16)" },
  { id: "everforest", name: "Everforest", bg: "#2D353B", side: "#232A2E", surf: "#343F44", bd: "rgba(211,198,170,.10)", tx: "#D3C6AA", mu: "#9DA9A0", ac: "#A7C080", acs: "rgba(167,192,128,.16)" },
  { id: "catppuccin-latte", name: "Catppuccin Latte", bg: "#EFF1F5", side: "#E6E9EF", surf: "#FFFFFF", bd: "rgba(76,79,105,.12)", tx: "#4C4F69", mu: "#6C6F85", ac: "#8839EF", acs: "rgba(136,57,239,.12)" }
];
const TAGS = { amber: { label: "Release", dot: "#e5a474" }, sky: { label: "Source", dot: "#7aa2f7" }, emerald: { label: "Verified", dot: "#4cc38a" }, rose: { label: "Locked", dot: "#e06c75" } };
const TABS = [
  { id: "workspace", label: "orbit-file-manager", path: "~/Projects/orbit-file-manager" },
  { id: "media", label: "Assets", path: "~/Projects/orbit-file-manager/Assets" },
  { id: "network", label: "Network", path: "network://saved-servers" }
];
const VIEWS = [["grid", "Grid"], ["details", "Details"], ["columns", "Columns"], ["tree", "Tree"]];
const FILES = [
  { id: "f-macos", name: "macos", kind: "folder", size: "22 items", modified: "Today, 15:02", tag: "sky", tab: "workspace",
    previewTitle: "macos/ — Avalonia 12 edition", previewMeta: "22 files · .NET 10 · Apple Silicon & Intel",
    previewSnippet: "macos/\n├── Orbit.macOS.csproj\n├── build-release.sh\n├── packaging/Info.plist\n└── src/Trash.cs",
    children: [["Orbit.macOS.csproj", "code", "3.4 KB"], ["build-release.sh", "code", "2.1 KB"], ["Info.plist", "code", "1.5 KB"], ["Trash.cs", "code", "9.6 KB"]] },
  { id: "f-linux", name: "linux", kind: "folder", size: "48 items", modified: "Today, 14:20", tag: "sky", tab: "workspace",
    previewTitle: "linux/ — Avalonia 12 edition", previewMeta: "48 files · .NET 10 · Wayland & X11",
    previewSnippet: "linux/\n├── Orbit.Linux.csproj\n├── packaging/install.sh\n├── src/MainWindow.axaml\n└── src/Trash.cs",
    children: [["Orbit.Linux.csproj", "code", "1.9 KB"], ["MainWindow.axaml", "code", "24.6 KB"], ["Trash.cs", "code", "11.4 KB"], ["install.sh", "code", "3.2 KB"]] },
  { id: "f-themes", name: "Themes.cs", kind: "code", size: "6.8 KB", modified: "Today, 11:08", tag: "sky", tab: "workspace",
    previewTitle: "Themes.cs — DynamicResource palette", previewMeta: "C# · 15 fixed themes + Wallpaper sync",
    previewSnippet: "public static void Apply(string name, int transparency)\n{\n  var t = Find(name);\n  // Writes DynamicResource brushes so the running app restyles live\n}" },
  { id: "f-vault", name: "tax-records-2026.orbitlock", kind: "lock", size: "42.6 MB", modified: "Yesterday", tag: "rose", tab: "workspace",
    previewTitle: "tax-records-2026.orbitlock", previewMeta: "AES-256-GCM · PBKDF2-SHA256 (600,000 iterations)",
    previewSnippet: "Header: ORBITLK1 (version 1)\nChunk size: 1 MB authenticated AEAD\nCross-OS: Unlocks on Windows, macOS, and Linux" },
  { id: "f-arc", name: "Orbit-1.0.12-linux-x64.tar.gz", kind: "archive", size: "38.4 MB", modified: "Dec 11, 09:42", tag: "amber", tab: "workspace",
    previewTitle: "Orbit-1.0.12-linux-x64.tar.gz", previewMeta: "Compressed TAR · Browseable as arc: virtual folder",
    previewSnippet: "arc:Orbit-1.0.12-linux-x64.tar.gz::\n├── orbit\n├── install.sh\n├── uninstall.sh\n└── icons/",
    children: [["orbit", "code", "68.1 MB"], ["install.sh", "code", "3.2 KB"], ["uninstall.sh", "code", "1.8 KB"]] },
  { id: "f-readme", name: "README.md", kind: "doc", size: "21.4 KB", modified: "Today, 15:10", tag: "emerald", tab: "workspace",
    previewTitle: "README.md — Documentation", previewMeta: "Markdown",
    previewSnippet: "# Orbit\nA fast, modern file manager for Windows 10 and 11 — and Linux.\nTabs, four views, instant search, previews, archives, split panes." },
  { id: "f-photo", name: "studio-desk.heic", kind: "image", size: "4.8 MB", modified: "Dec 09, 17:30", tag: "amber", tab: "media",
    previewTitle: "studio-desk.heic — Image preview", previewMeta: "4032 × 3024 · Convert to JPG / PNG / TIFF / BMP / GIF",
    previewSnippet: "Local convert estimate (Windows WIC / ffmpeg):\n→ JPG (85%, 1920 px): 0.94 MB (−80%)\n→ PNG (lossless): 6.12 MB" },
  { id: "f-icons", name: "Assets/icons", kind: "folder", size: "8 packs", modified: "Nov 27, 07:34", tag: "emerald", tab: "media",
    previewTitle: "Assets/icons — Bundled icon themes", previewMeta: "Material (1,100+), Papirus, Adwaita, Colloid, Candy, Phosphor, Devicon",
    previewSnippet: "├── material-icons.json\n├── papirus.json\n├── phosphor.json\n└── devicon.json",
    children: [["papirus.json", "code", "248 KB"], ["phosphor.json", "code", "192 KB"]] },
  { id: "n-smb", name: "smb://nas.local/archive", kind: "folder", size: "2.4 TB free", modified: "Mounted", tag: "emerald", tab: "network",
    previewTitle: "SMB / Samba share", previewMeta: "Windows native SMB · Linux GVfs (gio mount)",
    previewSnippet: "Address: smb://nas.local/archive\nCredentials: Prompted per session, never stored by Orbit" },
  { id: "n-sftp", name: "sftp://deploy@prod-box/var/www", kind: "folder", size: "142 items", modified: "Connected", tag: "sky", tab: "network",
    previewTitle: "SFTP (SSH.NET)", previewMeta: "Uses ~/.ssh keys · Host fingerprint verified",
    previewSnippet: "Host key: ssh-ed25519 SHA256:9xK...mQ2 (Trusted)\nActions: Upload, Download, Open SSH terminal" }
];
const byId = (id) => FILES.find((f) => f.id === id);

const S = {
  theme: "catppuccin-mocha", view: "grid", tab: "workspace", q: "", tag: null, sel: "f-linux",
  split: false, preview: false, open: { "f-linux": true }, drop: ["f-vault"], over: false,
  splitFiles: ["OrbitSetup-1.0.12.exe", "Orbit-1.0.4-osx-arm64.zip", "Orbit-1.0.12-linux-x64.tar.gz", "SHA256SUMS.txt"]
};
const sim = $("#sim"), themeWrap = $("#themes");
let lastPane = "";

function visible() {
  const q = S.q.trim().toLowerCase();
  return FILES.filter((f) => {
    const inTab = q || S.tag ? true : f.tab === S.tab;
    const inTag = S.tag ? f.tag === S.tag : true;
    const hit = !q || f.name.toLowerCase().includes(q) || f.kind.includes(q);
    return inTab && inTag && hit;
  });
}

function renderThemes() {
  themeWrap.innerHTML = THEMES.map((t) => `<button type="button" class="chip" data-theme="${t.id}" aria-pressed="${t.id === S.theme}"><span class="sw" style="background:linear-gradient(135deg, ${t.bg} 50%, ${t.ac} 50%)"></span>${esc(t.name)}</button>`).join("");
}

function filesHTML(list, cur) {
  if (!list.length) return `<div class="empty"><p>No matching files</p><p>Clear the filter or switch tabs to see all files.</p></div>`;
  const sel = (f) => f.id === cur.id;
  if (S.view === "grid") {
    return `<div class="g">${list.map((f) => `
      <div class="gi${sel(f) ? " sel" : ""}" role="button" tabindex="-1" draggable="true" data-pick="${f.id}" data-drag="${f.id}">
        <div class="gi-top">${ic(f.kind)}<span class="r">${f.tag ? `<span class="d" style="background:${TAGS[f.tag].dot}"></span>` : ""}<button type="button" class="add" data-add="${f.id}" title="Add to Dropzone" aria-label="Add ${esc(f.name)} to Dropzone">${ic("plus")}</button></span></div>
        <span class="nm">${esc(f.name)}</span><span class="mt">${esc(f.size)} · ${esc(f.modified)}</span>
      </div>`).join("")}</div>`;
  }
  if (S.view === "details") {
    return `<table class="dt"><thead><tr><th>Name</th><th>Kind</th><th>Modified</th><th>Size</th></tr></thead><tbody>${list.map((f) => `
      <tr class="${sel(f) ? "sel" : ""}" data-pick="${f.id}" draggable="true" data-drag="${f.id}"><td><span class="nmc">${ic(f.kind)}<span>${esc(f.name)}</span></span></td><td>${f.kind}</td><td>${esc(f.modified)}</td><td>${esc(f.size)}</td></tr>`).join("")}</tbody></table>`;
  }
  if (S.view === "columns") {
    const right = cur.children
      ? `<div class="col-h">Contents</div>${cur.children.map(([n, k, z]) => `<div class="sub"><span class="nmc">${ic(k)}<span>${esc(n)}</span></span><span class="z">${z}</span></div>`).join("")}`
      : `<div class="col-h">Details</div><div class="sub" style="display:block"><div>${esc(cur.name)}</div><div class="z" style="margin-top:4px">${esc(cur.previewMeta)}</div></div>`;
    return `<div class="cols"><div>${list.map((f) => `<button type="button" class="crow${sel(f) ? " sel" : ""}" data-pick="${f.id}"><span class="nmc">${ic(f.kind)}<span>${esc(f.name)}</span></span>${ic("right")}</button>`).join("")}</div><div>${right}</div><div><div class="pv-box"><b>${esc(cur.previewTitle)}</b><pre>${esc(cur.previewSnippet)}</pre></div></div></div>`;
  }
  return list.map((f) => {
    const open = !!S.open[f.id];
    return `<div><div class="tree-row${sel(f) ? " sel" : ""}" data-pick="${f.id}"><span class="nmc">${f.children ? `<button type="button" class="tg" data-toggle="${f.id}" aria-label="Toggle ${esc(f.name)}" aria-expanded="${open}">${ic(open ? "down" : "right")}</button>` : `<span class="sp"></span>`}${ic(f.kind)}<span>${esc(f.name)}</span></span><span class="z">${esc(f.size)}</span></div>${f.children && open ? `<div class="tree-kids">${f.children.map(([n, k, z]) => `<div class="tree-kid"><span class="nmc">${ic(k)}<span>${esc(n)}</span></span><span class="z">${z}</span></div>`).join("")}</div>` : ""}</div>`;
  }).join("");
}

function render() {
  const t = THEMES.find((x) => x.id === S.theme);
  for (const k of ["bg", "side", "surf", "bd", "tx", "mu", "ac", "acs"]) sim.style.setProperty("--" + k, t[k]);
  const list = visible();
  const cur = list.find((f) => f.id === S.sel) || list[0] || FILES[0];
  const tab = TABS.find((x) => x.id === S.tab);
  const pane = S.split ? "split" : S.preview ? "preview" : "";

  const focused = document.activeElement && document.activeElement.id === "simFilter";
  const caret = focused ? document.activeElement.selectionStart : null;

  sim.innerHTML = `
  <div class="sim-bar">
    <div class="sim-l"><span class="dots" aria-hidden="true"><i></i><i></i><i></i></span>
      ${TABS.map((x) => `<button type="button" class="tab${S.tab === x.id && !S.tag ? " on" : ""}" data-tab="${x.id}">${esc(x.label)}</button>`).join("")}</div>
    <div class="sim-r">
      <div class="views" role="group" aria-label="View">${VIEWS.map(([id, label]) => `<button type="button" class="tool${S.view === id ? " on" : ""}" data-view="${id}" aria-pressed="${S.view === id}">${ic(id)}<span>${label}</span></button>`).join("")}</div>
      <button type="button" class="tool out${S.split ? " on" : ""}" data-act="split" aria-pressed="${S.split}">${ic("split")}<span>Split</span></button>
      <button type="button" class="tool out${S.preview ? " on" : ""}" data-act="preview" aria-pressed="${S.preview}">${ic("eye")}<span>Preview</span></button>
    </div>
  </div>
  <div class="sim-path">
    <span class="p">${ic("folder")}<span>${esc(S.tag ? "tag://" + TAGS[S.tag].label : tab.path)}</span></span>
    <label class="filter">${ic("search")}<span class="sr">Filter files</span><input id="simFilter" type="text" placeholder="Filter files" value="${esc(S.q)}" autocomplete="off" />${S.q ? `<button type="button" data-act="clear" aria-label="Clear filter">${ic("x")}</button>` : ""}</label>
  </div>
  <div class="sim-body">
    <aside class="sim-side">
      <div><div class="side-h">Tags</div>${Object.entries(TAGS).map(([k, v]) => `<button type="button" class="tagbtn${S.tag === k ? " on" : ""}" data-tag="${k}" aria-pressed="${S.tag === k}"><span class="d" style="background:${v.dot}"></span>${v.label}</button>`).join("")}</div>
      <div class="drop${S.over ? " over" : ""}" id="drop">
        <div class="drop-h"><span>${ic("inbox")}Dropzone</span><span style="color:var(--mu)">${S.drop.length}</span></div>
        ${S.drop.length === 0 ? `<p>Drag files here to collect them across folders.</p>` : `${S.drop.slice(0, 3).map((id) => { const f = byId(id); return `<div class="drop-item"><span>${esc(f.name)}</span><button type="button" data-undrop="${id}" aria-label="Remove ${esc(f.name)}">${ic("x")}</button></div>`; }).join("")}
        <div class="drop-act"><button type="button" class="mv" data-act="move">Move to split</button><button type="button" class="cl" data-act="cleardrop" aria-label="Clear Dropzone">${ic("trash")}</button></div>`}
      </div>
    </aside>
    <div class="sim-main">
      <div class="sim-files">${filesHTML(list, cur)}</div>
      ${pane === "split" ? `<div class="pane${lastPane === "split" ? " stay" : ""}"><div class="pane-h"><span style="color:var(--ac);font-family:var(--mono);font-size:11.5px">~/Releases/v1.0.12</span><button type="button" data-act="split" aria-label="Close split pane">${ic("x")}</button></div>${S.splitFiles.map((n) => `<div class="row">${ic("archive")}<span>${esc(n)}</span></div>`).join("")}</div>` : ""}
      ${pane === "preview" ? `<div class="pane${lastPane === "preview" ? " stay" : ""}"><div class="pane-h"><span style="color:var(--mu)">Quick preview</span><button type="button" data-act="preview" aria-label="Close quick preview">${ic("x")}</button></div><div class="pv-title">${ic(cur.kind)}<span>${esc(cur.previewTitle)}</span></div><p class="pv-meta">${esc(cur.previewMeta)}</p><pre>${esc(cur.previewSnippet)}</pre></div>` : ""}
    </div>
  </div>
  <div class="sim-status"><span>${list.length} items · Selected: ${esc(cur.name)}</span><span>Theme: ${esc(t.name)}</span></div>`;
  // panes animate in only when they first open, not on every re-render
  $$(".pane.stay", sim).forEach((p) => { p.style.animation = "none"; });
  lastPane = pane;
  if (focused) { const inp = $("#simFilter"); inp.focus(); if (caret != null) inp.setSelectionRange(caret, caret); }
}

const addDrop = (id) => { if (!S.drop.includes(id)) S.drop.push(id); };

sim.addEventListener("click", (e) => {
  const el = e.target.closest("button, [data-pick]");
  if (!el || !sim.contains(el)) return;
  const d = el.dataset;
  if (d.add) { e.stopPropagation(); addDrop(d.add); }
  else if (d.toggle) { S.open[d.toggle] = !S.open[d.toggle]; }
  else if (d.undrop) { S.drop = S.drop.filter((x) => x !== d.undrop); }
  else if (d.tab) { S.tab = d.tab; S.tag = null; }
  else if (d.view) { S.view = d.view; }
  else if (d.tag) { S.tag = S.tag === d.tag ? null : d.tag; }
  else if (d.act === "split") { S.split = !S.split; if (S.split) S.preview = false; }
  else if (d.act === "preview") { S.preview = !S.preview; if (S.preview) S.split = false; }
  else if (d.act === "clear") { S.q = ""; }
  else if (d.act === "cleardrop") { S.drop = []; }
  else if (d.act === "move") {
    const names = S.drop.map((id) => byId(id).name);
    if (names.length) { S.split = true; S.preview = false; S.splitFiles = [...new Set([...names, ...S.splitFiles])]; S.drop = []; }
  }
  else if (d.pick) { S.sel = d.pick; }
  else return;
  render();
});
sim.addEventListener("dblclick", (e) => {
  const el = e.target.closest("[data-pick]");
  if (!el) return;
  S.sel = el.dataset.pick; S.preview = true; S.split = false; render();
});
sim.addEventListener("input", (e) => { if (e.target.id === "simFilter") { S.q = e.target.value; render(); } });
sim.addEventListener("dragstart", (e) => { const el = e.target.closest("[data-drag]"); if (el) e.dataTransfer.setData("text/plain", el.dataset.drag); });
sim.addEventListener("dragover", (e) => { if (e.target.closest("#drop")) { e.preventDefault(); if (!S.over) { S.over = true; $("#drop").classList.add("over"); } } });
sim.addEventListener("dragleave", (e) => { if (e.target.closest("#drop") && !e.relatedTarget?.closest?.("#drop")) { S.over = false; $("#drop").classList.remove("over"); } });
sim.addEventListener("drop", (e) => {
  if (!e.target.closest("#drop")) return;
  e.preventDefault(); S.over = false;
  const id = e.dataTransfer.getData("text/plain");
  if (byId(id)) addDrop(id);
  render();
});
addEventListener("keydown", (e) => {
  const tag = e.target.tagName;
  if (tag === "INPUT" || tag === "TEXTAREA") return;
  if (e.code === "Space" && document.activeElement?.closest("#sim")) {
    if (e.target.tagName === "BUTTON" && e.target !== sim) return;
    e.preventDefault(); S.preview = !S.preview; if (S.preview) S.split = false; render(); sim.focus();
  } else if (e.key === "Escape" && S.preview) { S.preview = false; render(); }
});
themeWrap.addEventListener("click", (e) => {
  const b = e.target.closest("[data-theme]");
  if (!b) return;
  S.theme = b.dataset.theme; renderThemes(); render();
});

renderThemes();
render();
})();
