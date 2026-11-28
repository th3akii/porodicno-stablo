// Drawing layer only. C# owns the data and calls familyTree.update(people, edit, activeKey);
// every re-render is a keyed D3 join so cards, links and the viewport animate between states.
const CARD_W = 214, CARD_H = 72, PAIR_GAP = 12, SIBLING_GAP = 40, LEVEL_H = 190;
const STAGGER = 70, LEAVE_MS = 250;
const DURATION = matchMedia("(prefers-reduced-motion: reduce)").matches ? 0 : 650;
const EASE = d3.easeCubicOut;

const SLOT_LABEL = { child: "Dodaj dete", spouse: "Dodaj supružnika", first: "Dodaj prvu osobu" };
const PLUS_ICON = `<svg class="slot__plus" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>`;
const CLOSE_ICON = `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"/></svg>`;

let host, stage, links, zoom, dotnet, bounds, wasEdit;

const initial = (s) => [...s][0]?.toUpperCase() ?? "";
const slotKey = (s) => `${s.type}:${s.relatedId ?? ""}`;
const keyOf = (d) => (d.data.slot ? slotKey(d.data.slot) : `p:${d.data.person.id}`);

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
  d3.select(host).call(zoom);
  document.getElementById("tree-fit").onclick = () => fit(true);
}

function fit(animate) {
  if (!bounds) return;
  const { width, height } = host.getBoundingClientRect();
  const k = Math.min(1, (width - 96) / bounds.w, (height - 96) / bounds.h);
  const t = d3.zoomIdentity
    .translate((width - bounds.w * k) / 2 - bounds.x * k, (height - bounds.h * k) / 2)
    .scale(k);
  const sel = d3.select(host);
  (animate ? sel.transition().duration(DURATION).ease(EASE) : sel).call(zoom.transform, t);
}

// Flat people -> nested tree. In edit mode every couple gets a trailing "add child" ghost leaf.
function buildTree(people, edit) {
  const spouses = new Map(people.filter((p) => p.spouseOfId != null).map((p) => [p.spouseOfId, p]));
  const node = (person) => ({
    person,
    spouse: spouses.get(person.id),
    children: [
      ...people.filter((c) => c.parentId === person.id).map(node),
      ...(edit ? [{ slot: { type: "child", relatedId: person.id } }] : []),
    ],
  });
  const root = people.find((p) => p.parentId == null && p.spouseOfId == null);
  if (root) return node(root);
  return edit ? { slot: { type: "first", relatedId: null } } : { children: [] };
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
  el.append("button").attr("type", "button").attr("class", "person__remove").attr("aria-label", `Ukloni osobu: ${full}`)
    .html(CLOSE_ICON)
    .on("click", () => dotnet.invokeMethodAsync("OnRemove", p.id));
}

function update(people, edit, activeKey) {
  const byId = new Map(people.map((p) => [p.id, p]));
  const data = buildTree(people, edit);
  const root = d3.hierarchy(data);

  const hasPair = (d) => d.data.person && (d.data.spouse || edit);
  const nodeWidth = (d) => (hasPair(d) ? CARD_W * 2 + PAIR_GAP : CARD_W);
  d3.tree()
    .nodeSize([1, LEVEL_H])
    .separation((a, b) => (nodeWidth(a) + nodeWidth(b)) / 2 + SIBLING_GAP)(root);

  // One flat list of cards (people, spouses, add-slots), each keyed so D3 can move rather than recreate it.
  const items = [];
  root.each((d) => {
    const left = d.x - nodeWidth(d) / 2;
    const base = { x: left, y: d.y, depth: d.depth };
    if (d.data.slot) return items.push({ ...base, key: slotKey(d.data.slot), slot: d.data.slot });
    if (!d.data.person) return; // empty tree outside edit mode: nothing to draw
    items.push({ ...base, key: `p:${d.data.person.id}`, person: d.data.person });
    const spouseBase = { ...base, x: left + CARD_W + PAIR_GAP, spouseCard: true };
    if (d.data.spouse) items.push({ ...spouseBase, key: `p:${d.data.spouse.id}`, person: d.data.spouse });
    else if (edit) items.push({ ...spouseBase, key: `spouse:${d.data.person.id}`, slot: { type: "spouse", relatedId: d.data.person.id } });
  });

  stage.selectAll(".card").data(items, (d) => d.key).join(
    (enter) => enter.append((d) => document.createElement(d.slot ? "button" : "div")).each(function (d) { buildCard(d3.select(this), d, byId); }),
    (upd) => upd.interrupt().classed("is-leaving", false),
    (exit) => exit.classed("is-leaving", true).transition().duration(LEAVE_MS).remove(),
  )
    .classed("is-spouse", (d) => !!d.spouseCard)
    .classed("is-active", (d) => d.key === activeKey)
    .style("--depth", (d) => d.depth)
    .style("left", (d) => `${d.x}px`)
    .style("top", (d) => `${d.y}px`);

  // Elbow connectors from the couple's midpoint to each child's top edge.
  const midY = (l) => l.source.y + CARD_H + (LEVEL_H - CARD_H) / 2;
  const pathOf = (l) => `M${l.source.x},${l.source.y + CARD_H / 2} V${midY(l)} H${l.target.x} V${l.target.y}`;
  links.selectAll("path").data(root.links(), (l) => keyOf(l.target)).join(
    (enter) => enter.append("path").attr("d", pathOf).style("opacity", 0)
      .call((s) => s.transition().delay((l) => l.target.depth * STAGGER).duration(DURATION).style("opacity", 1)),
    (upd) => upd.interrupt().call((s) => s.transition().duration(DURATION).ease(EASE).attr("d", pathOf).style("opacity", 1)),
    (exit) => exit.transition().duration(LEAVE_MS).style("opacity", 0).remove(),
  ).classed("is-ghost", (l) => !!l.target.data.slot);

  const x0 = d3.min(items, (d) => d.x) ?? 0;
  const x1 = d3.max(items, (d) => d.x + CARD_W) ?? CARD_W;
  bounds = { x: x0, w: x1 - x0, h: root.height * LEVEL_H + CARD_H };
  // Refit when edit mode flips (the ghost row changes the tree's size); never on add, so the user's pan/zoom stays.
  if (wasEdit !== edit) fit(wasEdit !== null);
  wasEdit = edit;
}

function focusFirst(selector) {
  document.querySelector(`${selector} input, ${selector} .panel__cancel`)?.focus();
}

window.familyTree = { init, update, focusFirst };
