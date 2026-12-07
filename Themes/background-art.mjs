/**
 * Draws one theme background (SPEC-46) as SVG text: a brushed-metal plate on the upper left, a coloured
 * grid on the lower right split by a diagonal, rods, lights, and a riveted disc and badge showing the
 * theme's emblem. Shapes and gradients only, no filters, so low-cost tablets draw it quickly.
 */
import { emblems, point, round } from "./emblems.mjs";

const width = 1600;
const height = 1200;
const disc = { x: 1210, y: 885 };
const edgeTop = { x: 1600, y: 0 };
const edgeBottom = { x: 180, y: 1200 };

export function renderBackground(theme) {
  const emblem = emblems[theme.emblem];
  if (!emblem) {
    throw new Error(`Theme ${theme.name} names unknown emblem ${theme.emblem}.`);
  }
  const art = emblem();
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${width} ${height}" width="${width}" height="${height}" preserveAspectRatio="xMaxYMax slice">`,
    definitions(theme),
    `<rect width="${width}" height="${height}" fill="url(#plate)"/>`,
    `<rect width="${width}" height="${height}" fill="url(#brush)" opacity="0.5"/>`,
    engravings(),
    colourPanel(theme),
    edgeBevel(),
    lightTab(),
    vents(),
    topRod(),
    lightRow(),
    colourRod(),
    lowerPlate(),
    discWithEmblem(art),
    badge(art),
    rivets(),
    "</svg>",
    "",
  ].join("\n");
}

function definitions({ base, light }) {
  return `<defs>
<linearGradient id="plate" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#D9D9D9"/><stop offset="0.55" stop-color="#BDBDBD"/><stop offset="1" stop-color="#A4A4A4"/></linearGradient>
<linearGradient id="brush" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="0" y2="7" spreadMethod="repeat"><stop offset="0" stop-color="#FFFFFF" stop-opacity="0.12"/><stop offset="0.5" stop-color="#000000" stop-opacity="0.05"/><stop offset="1" stop-color="#FFFFFF" stop-opacity="0.12"/></linearGradient>
<linearGradient id="band" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#E4E4E4"/><stop offset="1" stop-color="#B6B6B6"/></linearGradient>
<linearGradient id="bevel" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#9C9C9C"/><stop offset="0.5" stop-color="#EDEDED"/><stop offset="1" stop-color="#8E8E8E"/></linearGradient>
<linearGradient id="tube" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#7C7C7C"/><stop offset="0.3" stop-color="#F7F7F7"/><stop offset="0.6" stop-color="#C4C4C4"/><stop offset="1" stop-color="#5E5E5E"/></linearGradient>
<linearGradient id="groove" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8E8E8E"/><stop offset="1" stop-color="#E2E2E2"/></linearGradient>
<linearGradient id="slot" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#9A9A9A"/><stop offset="1" stop-color="#9A9A9A" stop-opacity="0"/></linearGradient>
<linearGradient id="raised" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#F4F4F4"/><stop offset="1" stop-color="#8C8C8C"/></linearGradient>
<linearGradient id="sunken" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#868686"/><stop offset="1" stop-color="#EAEAEA"/></linearGradient>
<linearGradient id="emblem-face-raised" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#EEEEEE"/><stop offset="1" stop-color="#C2C2C2"/></linearGradient>
<linearGradient id="emblem-face-sunken" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#8E8E8E"/><stop offset="1" stop-color="#B2B2B2"/></linearGradient>
<linearGradient id="emblem-flat" gradientUnits="userSpaceOnUse" x1="-180" y1="-200" x2="180" y2="200"><stop offset="0" stop-color="#E6E6E6"/><stop offset="1" stop-color="#B4B4B4"/></linearGradient>
<radialGradient id="face" cx="0.42" cy="0.38" r="0.7"><stop offset="0" stop-color="#EDEDED"/><stop offset="1" stop-color="#A9A9A9"/></radialGradient>
<radialGradient id="rivet" cx="0.35" cy="0.3" r="0.75"><stop offset="0" stop-color="#FFFFFF"/><stop offset="1" stop-color="#7E7E7E"/></radialGradient>
<radialGradient id="panel" gradientUnits="userSpaceOnUse" cx="1250" cy="980" r="1150"><stop offset="0" stop-color="${mix(base, light, 0.15)}"/><stop offset="0.55" stop-color="${base}"/><stop offset="1" stop-color="${mix(base, "#000000", 0.65)}"/></radialGradient>
<linearGradient id="shadow" gradientUnits="userSpaceOnUse" x1="890" y1="600" x2="980" y2="707"><stop offset="0" stop-color="#000000" stop-opacity="0.75"/><stop offset="1" stop-color="#000000" stop-opacity="0"/></linearGradient>
<radialGradient id="led" cx="0.4" cy="0.35" r="0.65"><stop offset="0" stop-color="${mix(light, "#FFFFFF", 0.65)}"/><stop offset="0.45" stop-color="${light}"/><stop offset="1" stop-color="${mix(base, "#000000", 0.25)}"/></radialGradient>
<clipPath id="panel-area"><path d="${panelPath()}"/></clipPath>
</defs>`;
}

function panelPath() {
  return `M${point(edgeTop)}L${width} ${height}L${point(edgeBottom)}Z`;
}

function colourPanel({ light }) {
  const lines = [];
  for (let x = 0; x <= width; x += 32) lines.push(`M${x} 0V${height}`);
  for (let y = 0; y <= height; y += 32) lines.push(`M0 ${y}H${width}`);
  return `<path d="${panelPath()}" fill="url(#panel)"/>
<g clip-path="url(#panel-area)"><path d="${lines.join("")}" stroke="${light}" stroke-width="1.5" stroke-opacity="0.3" fill="none"/></g>
<path d="${panelPath()}" fill="url(#shadow)"/>`;
}

function edgeBevel() {
  return `<path d="M1530 0L${point(edgeTop)}L${point(edgeBottom)}L110 1200Z" fill="url(#bevel)"/>`;
}

function engravings() {
  const lines = [
    "M0 640L100 560L100 300L240 300L600 0",
    "M100 395L300 395L770 0",
    "M100 455L690 455L1230 0",
  ];
  return lines
    .map(
      (d) =>
        `<path d="${d}" fill="none" stroke="#FFFFFF" stroke-opacity="0.8" stroke-width="2" transform="translate(1.5 1.5)"/><path d="${d}" fill="none" stroke="#7A7A7A" stroke-width="2"/>`,
    )
    .join("\n");
}

function lightTab() {
  const d = "M1290 0L1560 0L744 690L530 690A60 60 0 0 1 530 570L616 570Z";
  return `<path d="${d}" fill="url(#band)" stroke="#8A8A8A" stroke-width="2"/>
${lamp({ x: 522, y: 630 }, 46)}`;
}

function vents() {
  return Array.from(
    { length: 7 },
    (_, index) =>
      `<rect x="145" y="${490 + index * 45}" width="150" height="26" rx="13" fill="url(#groove)" stroke="#8E8E8E"/>`,
  ).join("\n");
}

function topRod() {
  return `<rect x="330" y="76" width="160" height="54" rx="27" fill="url(#slot)"/>
${lamp({ x: 362, y: 103 }, 0)}
<rect x="350" y="200" width="510" height="12" rx="6" fill="url(#tube)"/>
<circle cx="860" cy="206" r="18" fill="url(#rivet)" stroke="#6E6E6E"/>`;
}

function lightRow() {
  return [65, 145, 225, 305, 385].map((x) => lamp({ x, y: 887 }, 27)).join("\n");
}

function colourRod() {
  return `<rect x="470" y="864" width="${width - 470}" height="42" fill="url(#tube)"/>`;
}

function lowerPlate() {
  return `<path d="M440 1200L575 1005L${width} 1005L${width} ${height}Z" fill="url(#band)" stroke="#8A8A8A" stroke-width="2"/>
${lamp({ x: 600, y: 1135 }, 40)}
<path d="M630 1162C700 1120 760 1080 860 1090S980 1110 1030 1050" fill="none" stroke="#262626" stroke-width="4"/>`;
}

function discWithEmblem(art) {
  const { x, y } = disc;
  return `<circle cx="${x + 14}" cy="${y + 16}" r="286" fill="#000000" opacity="0.18"/>
<circle cx="${x + 8}" cy="${y + 10}" r="278" fill="#000000" opacity="0.25"/>
<circle cx="${x}" cy="${y}" r="272" fill="url(#raised)" stroke="#7A7A7A" stroke-width="2"/>
<circle cx="${x}" cy="${y}" r="256" fill="url(#sunken)"/>
<circle cx="${x}" cy="${y}" r="236" fill="url(#raised)"/>
<circle cx="${x}" cy="${y}" r="218" fill="url(#face)" stroke="#8A8A8A" stroke-width="2"/>
<g transform="translate(${x} ${y}) scale(1.12)">${art}</g>
${[
  { x: x - 212, y },
  { x: x + 212, y },
  { x, y: y - 212 },
  { x, y: y + 212 },
]
  .map(rivet)
  .join("")}`;
}

function badge(art) {
  return `<rect x="102" y="70" width="128" height="128" rx="4" fill="none" stroke="#FFFFFF" stroke-opacity="0.8" stroke-width="2" transform="translate(1.5 1.5)"/>
<rect x="102" y="70" width="128" height="128" rx="4" fill="url(#sunken)" fill-opacity="0.25" stroke="#7A7A7A" stroke-width="2"/>
<g transform="translate(166 134) scale(0.34)" opacity="0.6">${art}</g>`;
}

function rivets() {
  return [
    { x: 545, y: 18 },
    { x: 225, y: 272 },
    { x: 80, y: 312 },
    { x: 18, y: 633 },
    { x: 588, y: 1018 },
    { x: 1580, y: 1018 },
  ]
    .map(rivet)
    .join("\n");
}

function rivet(centre) {
  return `<circle cx="${round(centre.x)}" cy="${round(centre.y)}" r="8" fill="url(#rivet)" stroke="#6E6E6E"/>`;
}

function lamp(centre, recess) {
  const ring =
    recess > 0
      ? `<circle cx="${centre.x}" cy="${centre.y}" r="${recess}" fill="url(#sunken)" stroke="#8A8A8A"/>`
      : "";
  return `${ring}<circle cx="${centre.x}" cy="${centre.y}" r="17" fill="url(#led)" stroke="#4A4A4A"/><ellipse cx="${centre.x - 5}" cy="${centre.y - 7}" rx="6" ry="3.5" fill="#FFFFFF" opacity="0.75"/>`;
}

function mix(first, second, amount) {
  const a = channels(first);
  const b = channels(second);
  return `#${a
    .map((value, index) =>
      Math.round(value + (b[index] - value) * amount)
        .toString(16)
        .padStart(2, "0"),
    )
    .join("")
    .toUpperCase()}`;
}

function channels(hex) {
  return [1, 3, 5].map((start) => Number.parseInt(hex.slice(start, start + 2), 16));
}
