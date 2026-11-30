// Drawing layer only. C# owns the data and calls familyTree.update(people, edit, activeKey);
// every re-render is a keyed D3 join so cards, links and the viewport animate between states.
const CARD_W = 214, CARD_H = 72, PAIR_GAP = 12, EDIT_PAIR_GAP = 40, SIBLING_GAP = 40, LEVEL_H = 190;
const ROW_GAP = (LEVEL_H - CARD_H) / 2; // space between a card row and the elbow of its connectors
const STAGGER = 70, LEAVE_MS = 250;
const DURATION = matchMedia("(prefers-reduced-motion: reduce)").matches ? 0 : 650;
const EASE = d3.easeCubicOut;

const SLOT_LABEL = { child: "Dodaj dete", spouse: "Dodaj supružnika", parent: "Dodaj roditelja", first: "Dodaj prvu osobu" };
const PLUS_ICON = `<svg class="slot__plus" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>`;
const CLOSE_ICON = `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"/></svg>`;
const EDIT_ICON = `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16v4z"/></svg>`;

let host, stage, links, zoom, dotnet, bounds, wasEdit;

const initial = (s) => [...s][0]?.toUpperCase() ?? "";
const slotKey = (s) => `${s.type}:${s.relatedId ?? ""}`;

function init(hostId, dotnetRef) {
  dotnet = dotnetRef;
  wasEdit = null;
  host = document.getElementById(hostId);
  host.replaceChildren();

  stage = d3.select(host).append("div").attr("class", "tree__stage");
  links = stage.append("svg").attr("class", "tree__links").attr("aria-hidden", "true").append("g");

  const stageNode = stage.node();
  zoom = d3.zoom().scaleExtent([0.3, 2]).on("zoom", (e) => {
    stageNode.style.transform = `translate(${e.transform.x}px,${e.transform.y}px) scale(${e.transform.k})`;
  });
  // Pinch (ctrlKey wheel) zooms; two-finger scroll pans. Plain mouse wheel now pans too (ctrl+wheel zooms).
  zoom.filter((e) => (e.type === "wheel" ? e.ctrlKey : !e.button));
  d3.select(host).call(zoom).on("wheel.pan", (e) => {
    if (e.ctrlKey) return;
    e.preventDefault();
    d3.select(host).call(zoom.translateBy, -e.deltaX / d3.zoomTransform(host).k, -e.deltaY / d3.zoomTransform(host).k);
  });
  document.getElementById("tree-fit").onclick = () => fit(true);
}

function fit(animate) {
  if (!bounds) return;
  const { width: hostW, height } = host.getBoundingClientRect();
  const q = document.getElementById("queries");
  const left = q?.classList.contains("is-open") ? q.offsetLeft + q.offsetWidth : 0;
  const width = hostW - left;
  // Room above for the title/edit badge, below for the legend.
  const top = 110, bottom = 70, availH = height - top - bottom;
  const k = Math.min(1, (width - 96) / bounds.w, availH / bounds.h);
  const t = d3.zoomIdentity
    .translate(left + (width - bounds.w * k) / 2 - bounds.x * k, top + (availH - bounds.h * k) / 2 - bounds.y * k)
    .scale(k);
  const sel = d3.select(host);
  (animate ? sel.transition().duration(DURATION).ease(EASE) : sel).call(zoom.transform, t);
}

function inView(b) {
  const t = d3.zoomTransform(host);
  const { width, height } = host.getBoundingClientRect();
  return t.applyX(b.x) >= 0 && t.applyX(b.x + b.w) <= width && t.applyY(b.y) >= 0 && t.applyY(b.y + b.h) <= height;
}

// People -> positioned cards and connectors.
//
// A unit is a couple: a primary (SpouseOfId null) plus an optional spouse. Every person can have parents, and a
// parent is always a unit's primary, so the relations form a tree: units stack into generations (rows).
// d3.tree lays out one derived hierarchy where each unit hangs under its primary's parent unit. A spouse's
// parents are separate roots in the same row; invisible zero-width "pad" nodes put every root at its own depth
// and d3's contour packing keeps rows from overlapping. Connectors to a spouse's parents are drawn separately.
function computeLayout(people, edit) {
  if (people.length === 0) {
    const first = { key: "first:", slot: { type: "first", relatedId: null }, x: -CARD_W / 2, y: 0, depth: 0 };
    return { items: edit ? [first] : [], edges: [] };
  }

  const byId = new Map(people.map((p) => [p.id, p]));
  const spouseOf = new Map(people.filter((p) => p.spouseOfId != null).map((p) => [p.spouseOfId, p]));
  const units = new Map(people.filter((p) => p.spouseOfId == null).map((p) => [p.id, { primary: p, spouse: spouseOf.get(p.id) }]));
  const unitOf = (p) => units.get(p.spouseOfId ?? p.id);
  const hasParents = (p) => p.motherId != null || p.fatherId != null;
  const kids = (u) => people.filter((c) => [c.motherId, c.fatherId].some((id) => id != null && (id === u.primary.id || id === u.spouse?.id)));
  const parentUnit = (p) => (p && hasParents(p) ? unitOf(byId.get(p.motherId ?? p.fatherId)) : null);

  // Generation per unit, plus a left-to-right visit order: a unit's primary side before its spouse side.
  const gen = new Map(), visit = new Map(), spouseSideKey = new Map();
  const walk = (u, g) => {
    if (gen.has(u)) return;
    gen.set(u, g);
    visit.set(u, visit.size);
    const up = parentUnit(u.primary);
    if (up) walk(up, g - 1);
    spouseSideKey.set(u, visit.size - 0.5);
    const sp = parentUnit(u.spouse);
    if (sp) walk(sp, g - 1);
    kids(u).forEach((c) => walk(unitOf(c), g + 1));
  };
  units.forEach((u) => walk(u, 0));
  const base = Math.min(...gen.values());
  const rowOf = (u) => gen.get(u) - base;

  const wide = (u) => !!u.spouse || edit;
  // Edit mode draws more lines out of the couple's midpoint, so give them room between the partners.
  const pairGap = edit ? EDIT_PAIR_GAP : PAIR_GAP;
  const unitNode = (u) => {
    // A married child goes last: its spouse sits on its right, so siblings placed after it would land on the spouse's side.
    const children = kids(u).filter((c) => c.spouseOfId == null).map((c) => unitOf(c))
      .sort((a, b) => !!a.spouse - !!b.spouse).map(unitNode);
    const slot = { slot: { type: "child", relatedId: u.primary.id }, gen: rowOf(u) + 1 };
    // The add-child slot rides beside the first child, away from that child's spouse (and the spouse's parents),
    // instead of being a sibling that d3 would centre the parents over.
    if (edit && children.length) children[0].rider = slot;
    else if (edit) children.push(slot);
    return { unit: u, gen: rowOf(u), children };
  };
  const parentSlot = (person, g, children) => ({ slot: { type: "parent", relatedId: person.id }, gen: g, children });

  const roots = [];
  units.forEach((u) => {
    if (!hasParents(u.primary)) {
      const n = unitNode(u);
      const node = edit ? parentSlot(u.primary, n.gen - 1, [n]) : n;
      roots.push({ order: visit.get(u), top: node.gen, node });
    }
    if (edit && u.spouse && !hasParents(u.spouse)) {
      const g = rowOf(u) - 1;
      roots.push({ order: spouseSideKey.get(u), top: g, node: parentSlot(u.spouse, g, []) });
    }
  });
  roots.sort((a, b) => a.order - b.order);

  const topRow = Math.min(...roots.map((r) => r.top));
  const padded = roots.map((r) => {
    let n = r.node;
    for (let i = r.top - topRow; i > 0; i--) n = { pad: true, children: [n] };
    return n;
  });

  const width = (d) => (d.data.unit ? (wide(d.data.unit) ? CARD_W * 2 + pairGap : CARD_W) : d.data.slot ? CARD_W : 0);
  // When both partners have parents (or, in edit mode, a parent slot), anchor the couple at its left edge: the
  // primary's parents then sit up-left and the spouse's up-right, so their lines go to opposite sides.
  const anchoredLeft = (d) => !!(d.data.unit?.spouse && (edit || hasParents(d.data.unit.spouse)));
  const cardLeftExt = (d) => (anchoredLeft(d) ? 0 : width(d) / 2);
  const leftExt = (d) => cardLeftExt(d) + (d.data.rider ? CARD_W + SIBLING_GAP : 0);
  const rightExt = (d) => width(d) - cardLeftExt(d);
  // d3 doesn't promise which argument is the left node, so find out from the order under the common ancestor.
  const isLeftOf = (a, b) => {
    while (a.parent !== b.parent) { a = a.parent; b = b.parent; }
    return a.parent.children.indexOf(a) < a.parent.children.indexOf(b);
  };
  const root = d3.hierarchy({ pad: true, children: padded });
  d3.tree().nodeSize([1, LEVEL_H]).separation((a, b) => {
    const [l, r] = isLeftOf(a, b) ? [a, b] : [b, a];
    return rightExt(l) + leftExt(r) + SIBLING_GAP;
  })(root);
  // d3 centred the children under the anchor; move them back under the couple's midpoint.
  // shortcut: this shift isn't re-packed, so a wide neighbouring subtree could overlap; re-run layout per subtree if seen.
  root.each((d) => {
    if (anchoredLeft(d)) d.children?.forEach((c) => c.each((x) => { x.x += width(d) / 2; }));
  });

  const items = [], center = new Map(), nodeOf = new Map();
  root.each((d) => {
    const n = d.data;
    if (n.pad) return;
    const left = d.x - cardLeftExt(d), y = n.gen * LEVEL_H, depth = n.gen - topRow;
    if (n.rider) items.push({ key: slotKey(n.rider.slot), slot: n.rider.slot, x: left - SIBLING_GAP - CARD_W, y, depth });
    if (n.slot) return items.push({ key: slotKey(n.slot), slot: n.slot, x: left, y, depth });
    const u = n.unit;
    center.set(u, { x: left + width(d) / 2, y });
    items.push({ key: `p:${u.primary.id}`, person: u.primary, x: left, y, depth });
    const spouseCard = { x: left + CARD_W + pairGap, y, depth, spouseCard: true };
    if (u.spouse) items.push({ ...spouseCard, key: `p:${u.spouse.id}`, person: u.spouse });
    else if (edit) items.push({ ...spouseCard, key: `spouse:${u.primary.id}`, slot: { type: "spouse", relatedId: u.primary.id } });
  });

  // Connectors: elbow from the parent (couple midpoint, or a slot's bottom edge) to the child card's top centre.
  const at = new Map(items.map((i) => [i.key, i]));
  const edges = [];
  const connect = (from, to) => {
    const ghost = !!(from.slot || to.slot);
    edges.push({ key: to.key, ghost, depth: to.depth, sx: from.sx, sy: from.sy, tx: to.x + CARD_W / 2, ty: to.y });
  };
  const fromUnit = (u) => ({ sx: center.get(u).x, sy: center.get(u).y + CARD_H / 2 });
  const fromSlot = (key) => { const s = at.get(key); return { slot: true, sx: s.x + CARD_W / 2, sy: s.y + CARD_H }; };

  root.each((d) => {
    const n = d.data, p = d.parent?.data;
    if (n.pad || !p || p.pad) return;
    const to = at.get(n.slot ? slotKey(n.slot) : `p:${n.unit.primary.id}`);
    connect(p.slot ? fromSlot(slotKey(p.slot)) : fromUnit(p.unit), to);
    if (n.rider) connect(fromUnit(p.unit), at.get(slotKey(n.rider.slot)));
  });
  units.forEach((u) => {
    if (!u.spouse) return;
    const to = at.get(`p:${u.spouse.id}`);
    const up = parentUnit(u.spouse);
    if (up) connect(fromUnit(up), to);
    else if (edit) connect(fromSlot(`parent:${u.spouse.id}`), to);
  });

  return { items, edges };
}

function buildCard(el, d, byId) {
  if (d.slot) {
    const who = byId.get(d.slot.relatedId);
    el.attr("class", "card slot")
      .attr("type", "button")
      .attr("aria-label", who ? `${SLOT_LABEL[d.slot.type]}: ${who.firstName} ${who.lastName}` : SLOT_LABEL[d.slot.type])
      .html(PLUS_ICON)
      .on("click", (_, c) => dotnet.invokeMethodAsync("OnSlot", c.slot.type, c.slot.relatedId));
    el.append("span").text(SLOT_LABEL[d.slot.type]);
    return;
  }
  const p = d.person;
  const full = `${p.firstName} ${p.lastName}`;
  el.attr("class", "card person").attr("data-gender", p.gender.toLowerCase()).attr("title", full);
  el.append("span").attr("class", "person__mark").attr("aria-hidden", "true").text(initial(p.firstName) + initial(p.lastName));
  el.append("span").attr("class", "person__name").text(full);
  el.append("button").attr("type", "button").attr("class", "person__remove person__edit").attr("aria-label", `Izmeni osobu: ${full}`)
    .html(EDIT_ICON)
    .on("click", () => dotnet.invokeMethodAsync("OnEdit", p.id));
  el.append("button").attr("type", "button").attr("class", "person__remove").attr("aria-label", `Ukloni osobu: ${full}`)
    .html(CLOSE_ICON)
    .on("click", () => dotnet.invokeMethodAsync("OnRemove", p.id));
}

function update(people, edit, activeKey) {
  const byId = new Map(people.map((p) => [p.id, p]));
  const { items, edges } = computeLayout(people, edit);

  stage.selectAll(".card").data(items, (d) => d.key).join(
    (enter) => enter.append((d) => document.createElement(d.slot ? "button" : "div")).each(function (d) { buildCard(d3.select(this), d, byId); }),
    (upd) => upd.interrupt().classed("is-leaving", false).each(function (d) { this.replaceChildren(); buildCard(d3.select(this), d, byId); }),
    (exit) => exit.classed("is-leaving", true).transition().duration(LEAVE_MS).remove(),
  )
    .classed("is-spouse", (d) => !!d.spouseCard)
    .style("--pair-gap", `${edit ? EDIT_PAIR_GAP : PAIR_GAP}px`)
    .classed("is-active", (d) => d.key === activeKey)
    .style("--depth", (d) => d.depth)
    .style("left", (d) => `${d.x}px`)
    .style("top", (d) => `${d.y}px`);

  const pathOf = (l) => `M${l.sx},${l.sy} V${l.ty - ROW_GAP} H${l.tx} V${l.ty}`;
  links.selectAll("path").data(edges, (l) => l.key).join(
    (enter) => enter.append("path").attr("d", pathOf).style("opacity", 0)
      .call((s) => s.transition().delay((l) => l.depth * STAGGER).duration(DURATION).style("opacity", 1)),
    (upd) => upd.interrupt().call((s) => s.transition().duration(DURATION).ease(EASE).attr("d", pathOf).style("opacity", 1)),
    (exit) => exit.transition().duration(LEAVE_MS).style("opacity", 0).remove(),
  ).classed("is-ghost", (l) => l.ghost);

  const x0 = d3.min(items, (d) => d.x) ?? 0;
  const x1 = d3.max(items, (d) => d.x + CARD_W) ?? CARD_W;
  const y0 = d3.min(items, (d) => d.y) ?? 0;
  const y1 = d3.max(items, (d) => d.y + CARD_H) ?? CARD_H;
  const wasInView = bounds && inView(bounds);
  bounds = { x: x0, y: y0, w: x1 - x0, h: y1 - y0 };
  // Refit when edit mode flips (the ghost row changes the tree's size) or when growth pushes a fully
  // visible tree out of view. Otherwise leave the user's pan/zoom alone.
  if (wasEdit !== edit) fit(wasEdit !== null);
  else if (wasInView && !inView(bounds)) fit(true);
  wasEdit = edit;
}

function focusFirst(selector) {
  document.querySelector(`${selector} input, ${selector} .panel__cancel`)?.focus();
}

window.familyTree = { init, update, focusFirst, fit };
