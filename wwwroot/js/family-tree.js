// Placeholder data until the SQLite db exists. Each node is a person with an optional spouse and children.
const family = {
  name: "Osoba 1",
  spouse: { name: "Osoba 2" },
  children: [
    {
      name: "Osoba 3", spouse: { name: "Osoba 4" },
      children: [
        { name: "Osoba 5", spouse: { name: "Osoba 6" }, children: [{ name: "Osoba 7" }, { name: "Osoba 8" }] },
        { name: "Osoba 9" },
      ],
    },
    {
      name: "Osoba 10", spouse: { name: "Osoba 11" },
      children: [{ name: "Osoba 12", children: [{ name: "Osoba 13" }] }],
    },
  ],
};

const CARD_W = 214, CARD_H = 72, PAIR_GAP = 12, SIBLING_GAP = 40, LEVEL_H = 190;

const initials = (name) => name.split(" ").map((p) => p[0]).slice(0, 2).join("");

const nodeWidth = (d) => (d.data.spouse ? CARD_W * 2 + PAIR_GAP : CARD_W);

function personCard(p, left) {
  return `<div class="person" style="left:${left}px">
    <span class="person__mark" aria-hidden="true">${initials(p.name)}</span>
    <span class="person__name">${p.name}</span>
    ${p.years ? `<span class="person__years">${p.years}</span>` : ""}
  </div>`;
}

function render() {
  const host = document.getElementById("tree");
  if (!host) return;

  const root = d3.hierarchy(family);
  d3.tree()
    .nodeSize([1, LEVEL_H])
    .separation((a, b) => (nodeWidth(a) + nodeWidth(b)) / 2 + SIBLING_GAP)(root);

  const stage = d3.select(host).append("div").attr("class", "tree__stage");
  const svg = stage.append("svg").attr("class", "tree__links").attr("aria-hidden", "true");
  const links = svg.append("g");

  // Elbow connectors from the couple's midpoint to each child's top edge.
  const midY = (d) => d.y + CARD_H + (LEVEL_H - CARD_H) / 2;
  links.selectAll("path").data(root.links()).join("path")
    .attr("d", (l) => {
      const sx = l.source.x, sy = l.source.y + CARD_H / 2;
      const tx = l.target.x, ty = l.target.y;
      return `M${sx},${sy} V${midY(l.source)} H${tx} V${ty}`;
    });

  stage.selectAll(".node").data(root.descendants()).join("div")
    .attr("class", "node")
    .style("left", (d) => `${d.x - nodeWidth(d) / 2}px`)
    .style("top", (d) => `${d.y}px`)
    .style("width", (d) => `${nodeWidth(d)}px`)
    .html((d) => personCard(d.data, 0) + (d.data.spouse ? personCard(d.data.spouse, CARD_W + PAIR_GAP) : ""));

  // Fit the whole tree into view, then allow pan/zoom.
  const xs = root.descendants().map((d) => [d.x - nodeWidth(d) / 2, d.x + nodeWidth(d) / 2]).flat();
  const [x0, x1] = [Math.min(...xs), Math.max(...xs)];
  const treeW = x1 - x0, treeH = root.height * LEVEL_H + CARD_H;
  svg.attr("width", treeW + 2000).attr("height", treeH + 200).style("left", "-1000px").style("top", "-100px");
  links.attr("transform", "translate(1000,100)");
  const stageNode = stage.node();
  stageNode.style.transformOrigin = "0 0";

  const zoom = d3.zoom().scaleExtent([0.3, 2]).on("zoom", (e) => {
    stageNode.style.transform = `translate(${e.transform.x}px,${e.transform.y}px) scale(${e.transform.k})`;
  });
  const fit = () => {
    const { width, height } = host.getBoundingClientRect();
    const k = Math.min(1, (width - 96) / treeW, (height - 96) / treeH);
    const t = d3.zoomIdentity.translate((width - treeW * k) / 2 - x0 * k, (height - treeH * k) / 2).scale(k);
    d3.select(host).call(zoom.transform, t);
  };
  d3.select(host).call(zoom);
  fit();
  document.getElementById("tree-fit")?.addEventListener("click", fit);
}

document.addEventListener("DOMContentLoaded", render);
