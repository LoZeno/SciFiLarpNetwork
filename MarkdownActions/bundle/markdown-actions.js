// Built from MarkdownActions/src by `npm run bundle`; do not edit. It defines the global `MarkdownActions`.
"use strict";
var MarkdownActions = (() => {
  var __defProp = Object.defineProperty;
  var __getOwnPropDesc = Object.getOwnPropertyDescriptor;
  var __getOwnPropNames = Object.getOwnPropertyNames;
  var __hasOwnProp = Object.prototype.hasOwnProperty;
  var __export = (target, all) => {
    for (var name in all)
      __defProp(target, name, { get: all[name], enumerable: true });
  };
  var __copyProps = (to, from, except, desc) => {
    if (from && typeof from === "object" || typeof from === "function") {
      for (let key of __getOwnPropNames(from))
        if (!__hasOwnProp.call(to, key) && key !== except)
          __defProp(to, key, { get: () => from[key], enumerable: !(desc = __getOwnPropDesc(from, key)) || desc.enumerable });
    }
    return to;
  };
  var __toCommonJS = (mod) => __copyProps(__defProp({}, "__esModule", { value: true }), mod);

  // src/index.ts
  var index_exports = {};
  __export(index_exports, {
    buttons: () => buttons,
    press: () => press
  });

  // src/toolbarEdits.ts
  var lineMarkers = /^\s*(?:(?:[-*+>]|#{1,6}|\d{1,9}[.)]) )*/;
  var listMarkers = /^((?:\s*> ?)*)(\s*)((?:(?:[-*+]|#{1,6}|\d{1,9}[.)]) (?:(?:[-*+]|#{1,6}) )*)?)/;
  var asteriskRuns = /(?<![\\*])\*+/g;
  var phraseParts = /\\[^\p{L}\p{N}]|!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])|[\p{L}\p{N}*`]/gu;
  var divider = /^(?:[-*_=] *){3,}$/;
  var onlyPicture = /^!\[[^\]]*\](?:\([^)]*\)|\[[^\]]*\])$/;
  var codeFence = /^(?:`{3}(?=`*[^`]*$)|~{3})/;
  function wrap({ text, start, end }, marker) {
    const selected = selectedWords({ text, start, end });
    if (selected.length === 0 && text.slice(start, end).trim() !== "") {
      return { text, start, end };
    }
    const ended = start === end ? endEmphasis(text, end, marker) : null;
    if (ended !== null) {
      return ended;
    }
    const ranges = selected.length > 0 ? selected : [{ start: end, end }];
    const words = ranges.map((range) => withEmphasis(text, range, marker));
    const unmarked = words.map((range) => edgesWithout(text, range, marker));
    const removes = unmarked.every((edges) => edges !== null);
    let changed = "";
    let copied = 0;
    let newStart = null;
    for (const [index, range] of words.entries()) {
      const without = unmarked[index] ?? null;
      const kept = { ...range, open: "", words: text.slice(range.start, range.end), close: "" };
      const edges = without === null ? edgesWith(text, range, marker) : removes ? without : kept;
      changed += text.slice(copied, edges.start) + edges.open;
      newStart ??= changed.length;
      changed += edges.words;
      end = changed.length;
      changed += edges.close;
      copied = edges.end;
    }
    return { text: changed + text.slice(copied), start: newStart ?? start, end };
  }
  function edgesWithout(text, range, marker) {
    const size = marker.length;
    if (hasMarker(range.asterisks, marker)) {
      const words = text.slice(range.start, range.end);
      return { start: range.start - size, open: "", words, close: "", end: range.end + size };
    }
    const around = markersAround(text, range, marker);
    const { before, inside, after, outer } = around;
    if (!isWhollyMarked(text, around)) {
      return null;
    }
    const { start, end } = around.words;
    const opening = before.length % 2 === 1 ? before.at(-1) : void 0;
    const closing = after.length % 2 === 1 ? after[0] : void 0;
    const first = opening === void 0 ? "" : text.slice(opening.end, outer.start);
    const second = closing === void 0 ? "" : text.slice(outer.end, closing.start);
    const opens = [...first.matchAll(asteriskRuns)];
    const closes = [...second.matchAll(asteriskRuns)];
    const isNested = opens.length % 2 === 1 && closes.length % 2 === 1;
    const [beforeInner, innerOpen, inBefore] = splitAround(
      first,
      isNested ? opens.at(-1) : void 0
    );
    const [inAfter, innerClose, afterInner] = splitAround(second, isNested ? closes[0] : void 0);
    return {
      start: opening === void 0 ? outer.start : opening.end - size,
      open: markedUpToWords(beforeInner, marker) + innerOpen + markedUpToWords(inBefore, marker) + text.slice(outer.start, start),
      words: withoutMarkers(text, around.words, inside, marker),
      close: text.slice(end, outer.end) + markedFromWords(inAfter, marker) + innerClose + markedFromWords(afterInner, marker),
      end: closing === void 0 ? outer.end : closing.start + size
    };
  }
  function isWhollyMarked(text, { before, inside, words }) {
    let isMarked = before.length % 2 === 1;
    if (inside.length === 0) {
      return isMarked;
    }
    let start = words.start;
    for (const run of [...inside, { start: words.end, end: words.end }]) {
      const hasWords = partsOf(text.slice(start, run.start)).some(
        (part) => text[start + part.start] !== "*"
      );
      if (hasWords && !isMarked) {
        return false;
      }
      isMarked = !isMarked;
      start = run.end;
    }
    return true;
  }
  function splitAround(text, run) {
    if (run === void 0) {
      return [text, "", ""];
    }
    return [text.slice(0, run.index), run[0], text.slice(run.index + run[0].length)];
  }
  function markedUpToWords(text, marker) {
    const last = partsOf(text).at(-1);
    return last === void 0 ? text : marker + text.slice(0, last.end) + marker + text.slice(last.end);
  }
  function markedFromWords(text, marker) {
    const first = partsOf(text)[0];
    return first === void 0 ? text : text.slice(0, first.start) + marker + text.slice(first.start) + marker;
  }
  function edgesWith(text, range, marker) {
    const { before, inside, after, outer, words } = markersAround(text, range, marker);
    const { start, end } = words;
    const closing = before.at(-1);
    const opening = after[0];
    const startsInPhrase = before.length % 2 === 1;
    const endsInPhrase = after.length % 2 === 1;
    const joinsBefore = !startsInPhrase && closing !== void 0 && lengthOf(closing) === lengthOf(before.at(-2)) && partsOf(text.slice(closing.end, outer.start)).length === 0;
    const joinsAfter = !endsInPhrase && opening !== void 0 && lengthOf(opening) === lengthOf(after[1]) && partsOf(text.slice(outer.end, opening.start)).length === 0;
    return {
      start: joinsBefore ? closing.end - marker.length : start,
      open: joinsBefore ? text.slice(closing.end, start) : startsInPhrase ? "" : marker,
      words: withoutMarkers(text, words, inside, marker),
      close: joinsAfter ? text.slice(end, opening.start) : endsInPhrase ? "" : marker,
      end: joinsAfter ? opening.start + marker.length : end
    };
  }
  function withoutMarkers(text, { start, end }, runs, marker) {
    let kept = "";
    let copied = start;
    for (const run of runs) {
      kept += text.slice(copied, run.end - marker.length);
      copied = run.end;
    }
    return kept + text.slice(copied, end);
  }
  function markersAround(text, range, marker) {
    const runs = pairsOnLine(text, range, marker).flat().sort((one, other) => one.start - other.start);
    const isInside = (run) => run.end > range.start && run.start < range.end;
    const isMarker = (run) => hasMarker(lengthOf(run), marker);
    const inside = runs.filter(isInside);
    const words = {
      start: Math.min(range.start, inside[0]?.start ?? range.start),
      end: Math.max(range.end, inside.at(-1)?.end ?? range.end)
    };
    const outer = {
      start: Math.min(words.start, range.start - range.asterisks),
      end: Math.max(words.end, range.end + range.asterisks)
    };
    return {
      before: runs.filter((run) => !isInside(run) && run.start < outer.start).map((run) => ({ start: run.start, end: Math.min(run.end, outer.start) })).filter(isMarker),
      inside,
      after: runs.filter((run) => !isInside(run) && run.end > outer.end).map((run) => ({ start: Math.max(run.start, outer.end), end: run.end })).filter(isMarker),
      words,
      outer
    };
  }
  function pairsOnLine(text, range, marker) {
    const lineStart = startOfLine(text, range.start);
    const nextLine = text.indexOf("\n", range.end);
    const line = text.slice(lineStart, nextLine < 0 ? text.length : nextLine);
    const wordsStart = lineStart + (lineMarkers.exec(line)?.[0].length ?? 0);
    const openings = [];
    const pairs = [];
    for (const match of text.slice(wordsStart, lineStart + line.length).matchAll(asteriskRuns)) {
      const start = wordsStart + match.index;
      const run = { start, end: start + match[0].length };
      const follows = text.charAt(run.start - 1).trim() !== "";
      const precedes = text.charAt(run.end).trim() !== "";
      if (!hasMarker(lengthOf(run), marker)) {
        continue;
      }
      const opening = follows ? openings.pop() : void 0;
      if (opening !== void 0) {
        pairs.push([opening, run]);
      } else if (precedes) {
        openings.push(run);
      }
    }
    return pairs;
  }
  function lengthOf(range) {
    return range === void 0 ? 0 : range.end - range.start;
  }
  function partsOf(text) {
    return [...text.matchAll(phraseParts)].filter(([part]) => !part.startsWith("\\")).map((part) => ({ start: part.index, end: part.index + part[0].length }));
  }
  function endEmphasis(text, caret, marker) {
    const line = text.slice(startOfLine(text, caret), caret);
    const typed = line.slice(lineMarkers.exec(line)?.[0].length ?? 0);
    const words = typed.trimEnd();
    const runs = words.match(/\*+/g) ?? [];
    const isOpen = runs.filter((run) => hasMarker(run.length, marker)).length % 2 === 1;
    const isEmpty = hasMarker(asterisksAtEnd(words), marker);
    if (!isOpen || isEmpty || !hasMarker(asterisksAtStart(text.slice(caret)), marker)) {
      return null;
    }
    const spaces = typed.slice(words.length);
    const before = text.slice(0, caret - spaces.length) + marker + spaces;
    const end = before.length;
    return { text: before + text.slice(caret + marker.length), start: end, end };
  }
  function hasMarker(asterisks, marker) {
    return marker === "*" ? asterisks % 2 === 1 : asterisks >= 2;
  }
  function withEmphasis(text, range, marker) {
    const selected = text.slice(range.start, range.end);
    const start = range.start + asterisksAtStart(selected);
    const end = range.end - asterisksAtEnd(selected);
    const isPairAround = (kind) => pairsOnLine(text, range, kind).some(
      ([opening, closing]) => opening.end === start && closing.start === end
    ) || isAroundLoneMarker(text, { start, end }, kind);
    if (start < end && isPairAround(marker)) {
      return { start, end, asterisks: asterisksAround(text, { start, end }) };
    }
    const words = start < end && isPairAround(marker === "*" ? "**" : "*") ? { start, end } : range;
    const asterisks = asterisksAround(text, words);
    const italic = asterisks % 2;
    return {
      ...words,
      asterisks: range.start === range.end ? asterisks : marker === "*" ? asterisks - italic : italic
    };
  }
  function isAroundLoneMarker(text, words, marker) {
    const runs = [...text.slice(words.start, words.end).matchAll(asteriskRuns)];
    return hasMarker(asterisksAround(text, words), marker) && runs.filter((run) => hasMarker(run[0].length, marker)).length % 2 === 1;
  }
  function asterisksAround(text, { start, end }) {
    return Math.min(asterisksAtEnd(text.slice(0, start)), asterisksAtStart(text.slice(end)));
  }
  function startOfLine(text, position) {
    return position === 0 ? 0 : text.lastIndexOf("\n", position - 1) + 1;
  }
  function asterisksAtStart(text) {
    let count = 0;
    while (text[count] === "*") {
      count += 1;
    }
    return count;
  }
  function asterisksAtEnd(text) {
    let count = 0;
    while (text[text.length - 1 - count] === "*") {
      count += 1;
    }
    return count;
  }
  function selectedWords({ text, start, end }) {
    return wordLines(text).flatMap((line) => {
      if (onlyPicture.test(text.slice(line.start, line.end).trim())) {
        return [];
      }
      const from = Math.max(start, line.start);
      const selected = text.slice(from, Math.max(from, Math.min(end, line.end)));
      const words = selected.trim();
      const wordsStart = from + selected.length - selected.trimStart().length;
      return words === "" ? [] : [{ start: wordsStart, end: wordsStart + words.length }];
    });
  }
  function wordLines(text) {
    const lines = [];
    let openFence = "";
    let lineStart = 0;
    for (const line of text.split("\n")) {
      const markers = lineMarkers.exec(line)?.[0].length ?? 0;
      const fence = codeFence.exec(line.slice(markers).trim())?.[0] ?? "";
      if (openFence !== "") {
        openFence = fence === openFence ? "" : openFence;
      } else if (fence !== "") {
        openFence = fence;
      } else if (!divider.test(line.trim())) {
        lines.push({ start: lineStart + markers, end: lineStart + line.length });
      }
      lineStart += line.length + 1;
    }
    return lines;
  }
  function prefixLines({ text, start, end }, prefix) {
    const firstLine = startOfLine(text, start);
    const endsAfterLine = end > start && text[end - 1] === "\n";
    const nextLine = text.indexOf("\n", endsAfterLine ? end - 1 : end);
    const lastLineEnd = nextLine < 0 ? text.length : nextLine;
    const isOneLine = !text.slice(firstLine, lastLineEnd).includes("\n");
    const lines = wordLines(text).filter((line) => line.end >= firstLine && line.end <= lastLineEnd).map((line) => markedLine(text, line.end)).filter((line) => isOneLine || text.slice(line.start, line.end).trim() !== "");
    if (lines.length === 0) {
      return { text, start, end };
    }
    const kind = markerKind(prefix(1));
    const removes = lines.every((line) => markerKind(line.markers) === kind);
    let changed = "";
    let copied = 0;
    lines.forEach((line, index) => {
      const isSameKind = markerKind(line.markers) === kind;
      const replaced = isSameKind ? line.markers.indexOf(" ") + 1 : line.markers.length;
      const markersStart = line.start + line.quotes + (line.markers === "" ? 0 : line.indent);
      changed += text.slice(copied, markersStart) + (removes ? "" : prefix(index + 1));
      copied = markersStart + replaced;
    });
    changed += text.slice(copied);
    const grown = changed.length - text.length;
    if (start === end) {
      const caret = Math.max(firstLine, start + grown);
      return { text: changed, start: caret, end: caret };
    }
    return { text: changed, start: firstLine, end: lastLineEnd + grown };
  }
  function markedLine(text, end) {
    const start = startOfLine(text, end);
    const [, quotes = "", indent = "", markers = ""] = listMarkers.exec(text.slice(start, end)) ?? [];
    return { start, end, quotes: quotes.length, indent: indent.length, markers };
  }
  function markerKind(markers) {
    const first = markers.slice(0, markers.indexOf(" ") + 1);
    return first.replace(/^\d+[.)]/, "1.").replace(/^[*+]/, "-");
  }

  // src/press.ts
  var buttons = ["bold", "italic", "heading", "bulletedList", "numberedList"];
  var actions = {
    bold: (selection) => wrap(selection, "**"),
    italic: (selection) => wrap(selection, "*"),
    heading: (selection) => prefixLines(selection, () => "## "),
    bulletedList: (selection) => prefixLines(selection, () => "- "),
    numberedList: (selection) => prefixLines(selection, (position) => `${position}. `)
  };
  function press(button, { text, start, end }) {
    const action = actions[button];
    if (action === void 0) {
      throw new RangeError(`Unknown toolbar button: ${String(button)}`);
    }
    const from = clamp(Math.min(start, end), text.length);
    const to = clamp(Math.max(start, end), text.length);
    return action({ text, start: from, end: to });
  }
  function clamp(position, length) {
    return Math.min(Math.max(position, 0), length);
  }
  return __toCommonJS(index_exports);
})();
