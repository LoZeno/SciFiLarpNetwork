// Default item card template. Print on both sides of the paper, turned on the long edge: the odd pages hold the outside
// of the cards and the even pages the inside. Cut out the cards, fold them like a book and staple them. The outside never
// tells the name or the effect: the front has the type and the QR code, the back has the code to type, the public
// description (what the item looks like) and the charges. The card data and the localized labels come from cards.json;
// docs/architecture/item-cards.md describes its structure.
#let data = json("cards.json")
#let labels = data.labels

#let card-width = 105mm
#let card-height = 297mm / 4
#let card-padding = 5mm
#let largest-text = 9pt
#let smallest-text = 5pt
#let cut-line = 0.3pt + luma(160)
#let fold-line = (paint: luma(160), thickness: 0.3pt, dash: "dashed")

#set document(title: labels.documentTitle)
#set page(paper: "a4", margin: 0pt)
#set text(font: "Libertinus Serif", size: largest-text, lang: data.language)
#set par(spacing: 0.6em, leading: 0.45em)

// Shrinks the body and the footer under it, half a point at a time, until they fit; below the smallest size the body is cut
// and ends with "…", and the footer stays whole.
#let fit-to-box(body, footer: none) = layout(available => {
  let everything = {
    body
    parbreak()
    footer
  }
  let fits(size) = measure(block(width: available.width, text(size: size, everything))).height <= available.height
  let sizes = range(int(largest-text.pt() * 2), int(smallest-text.pt() * 2) - 1, step: -1).map(half => half * 0.5pt)
  // A very long text is slow to lay out, so the smallest size goes first and the search then halves the sizes that are left.
  let largest-fitting(sizes) = if sizes.len() == 1 { sizes.first() } else {
    let half = calc.quo(sizes.len(), 2)
    largest-fitting(if fits(sizes.at(half - 1)) { sizes.slice(0, half) } else { sizes.slice(half) })
  }
  let size = if fits(smallest-text) { largest-fitting(sizes) }
  if size != none {
    text(size: size, everything)
  } else {
    let last-lines = block(width: available.width, spacing: 0pt, inset: (top: 1mm), text(size: smallest-text, [#footer]))
    let room = available.height - if footer == none { 0pt } else { measure(last-lines).height }
    block(width: available.width, height: room, spacing: 0pt, {
      block(height: room, clip: true, text(size: smallest-text, body))
      place(bottom + right, box(fill: white, inset: (left: 2pt, top: 1pt), text(size: largest-text)[…]))
    })
    if footer != none { last-lines }
  }
})

// A label and a long text of which every line can break. Non-breaking spaces become normal ones, and so do tabs, which Typst
// prints with no width. A run of characters that could be wider than the panel may break anywhere. Lines do not break at a
// space next to some marks, as in ". . . .", so a text with a line that fills the whole panel, or would cross its edge, may
// break after every space.
#let labelled(label, body) = context {
  let panel-width = card-width - 2 * card-padding
  let paragraph(body) = [*#label:* #body]
  let words = (
    body
      .replace(regex("[\t\u{A0}\u{2007}\u{202F}]"), " ")
      .replace(regex("\S{28,}"), run => run.text.clusters().join("\u{200B}"))
  )
  let fits = measure(width: panel-width, paragraph(words)).width < panel-width
  paragraph(if fits { words } else { words.replace(regex("\s+"), space => space.text + "\u{200B}") })
}

// Bold text that wraps between words. Words wider than the panel are shrunk, so that they never cross the fold. Lines do not
// break at non-breaking spaces, so the words around one count as a single word.
#let fit-words(size, body) = layout(available => {
  let line(size, body) = text(size: size, weight: "bold", body)
  let widest = calc.max(1pt, ..body.split(regex("[\s--\u{A0}\u{2007}\u{202F}]+")).map(word => measure(line(size, word)).width))
  line(size * calc.min(1, available.width / widest), body)
})

#let front(card) = align(center + horizon, stack(
  spacing: 3mm,
  fit-words(11pt, card.itemType),
  image(bytes(card.qrSvg), format: "svg", width: 42mm),
))

// The charges have a row of their own, so that a long description never pushes them off the card.
#let back(card) = grid(
  columns: 100%,
  rows: (auto, 1fr, auto),
  row-gutter: (4mm, 2mm),
  align(center, {
    text(size: 8pt, upper(labels.code))
    linebreak()
    text(font: "DejaVu Sans Mono", size: 14pt, weight: "bold", card.code)
  }),
  fit-to-box({
    if card.description != none {
      labelled(labels.description, card.description)
    }
  }),
  if card.charges != none {
    [*#labels.charges:* #card.charges]
  },
)

#let name-page(card) = align(center + horizon, fit-words(14pt, card.name))

#let effect-page(card) = fit-to-box(
  if card.effect != none {
    labelled(labels.effect, card.effect)
  },
  footer: if card.expiresOn != none {
    [*#labels.expires:* #card.expiresOn]
  },
)

// One page of the sheet: every card is a row of two panels, and the fold runs between them.
#let side(cards, left-panel, right-panel, stroke: none) = grid(
  columns: (card-width, card-width),
  rows: card-height,
  stroke: stroke,
  ..cards.map(card => (left-panel(card), right-panel(card))).flatten().map(body =>
    block(width: 100%, height: 100%, inset: card-padding, body)),
)

// Lines are only on the outside: a printer that shifts the second side a little then leaves no line beside the cut.
#let outside-lines(column, row) = (
  y: cut-line,
  left: if column == 0 { cut-line } else { fold-line },
  right: if column == 0 { fold-line } else { cut-line },
)

#for (index, sheet-cards) in data.cards.chunks(4).enumerate() {
  if index > 0 { pagebreak() }
  side(sheet-cards, back, front, stroke: outside-lines)
  pagebreak()
  side(sheet-cards, name-page, effect-page)
}
