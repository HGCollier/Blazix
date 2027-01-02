// Blazix.Charts: the browser side of the recharts port. C# lays charts out and renders the SVG; this module does what
// needs the DOM: measuring text and containers, tracking the pointer and keyboard, and placing the tooltip.
// Ported from recharts (MIT, Copyright (c) 2015-present recharts): getStringSize, getRelativeCoordinate,
// calculateActiveTickIndex, inRangeOfSector and getTooltipTranslate.

const RADIAN = Math.PI / 180;

const SPAN_STYLE = {
  position: "absolute",
  top: "-20000px",
  left: "0",
  padding: "0",
  margin: "0",
  border: "none",
  whiteSpace: "pre",
};
const MEASUREMENT_SPAN_ID = "recharts_measurement_span";
const stringCache = new Map();

function measureText(text, style) {
  const key = `${text}|${style.fontSize || ""}|${style.letterSpacing || ""}`;
  const cached = stringCache.get(key);
  if (cached) {
    return cached;
  }
  let size;
  try {
    let span = document.getElementById(MEASUREMENT_SPAN_ID);
    if (!span) {
      span = document.createElement("span");
      span.setAttribute("id", MEASUREMENT_SPAN_ID);
      span.setAttribute("aria-hidden", "true");
      document.body.appendChild(span);
    }
    span.removeAttribute("style");
    Object.assign(span.style, SPAN_STYLE);
    if (style.fontSize) {
      span.style.fontSize = style.fontSize;
    }
    if (style.letterSpacing) {
      span.style.letterSpacing = style.letterSpacing;
    }
    span.textContent = `${text}`;
    const rect = span.getBoundingClientRect();
    size = [rect.width, rect.height];
  } catch {
    size = [0, 0];
  }
  if (stringCache.size > 2000) {
    stringCache.clear();
  }
  stringCache.set(key, size);
  return size;
}

function mathSign(value) {
  return value === 0 ? 0 : value > 0 ? 1 : -1;
}

function polarToCartesian(cx, cy, radius, angle) {
  return { x: cx + Math.cos(-RADIAN * angle) * radius, y: cy + Math.sin(-RADIAN * angle) * radius };
}

function relativeCoordinate(element, clientX, clientY) {
  const rect = element.getBoundingClientRect();
  const scaleX = element.offsetWidth > 0 ? rect.width / element.offsetWidth : 1;
  const scaleY = element.offsetHeight > 0 ? rect.height / element.offsetHeight : 1;
  return {
    relativeX: Math.round((clientX - rect.left) / scaleX),
    relativeY: Math.round((clientY - rect.top) / scaleY),
  };
}

function calculateActiveTickIndex(coordinate, ticks, unsortedTicks, axisType, range) {
  const len = ticks?.length ?? 0;
  if (len <= 1 || coordinate == null) {
    return 0;
  }
  if (axisType === "angleAxis" && range != null && Math.abs(Math.abs(range[1] - range[0]) - 360) <= 1e-6) {
    for (let i = 0; i < len; i++) {
      const before = i > 0 ? unsortedTicks[i - 1]?.coordinate : unsortedTicks[len - 1]?.coordinate;
      const cur = unsortedTicks[i]?.coordinate;
      const after = i >= len - 1 ? unsortedTicks[0]?.coordinate : unsortedTicks[i + 1]?.coordinate;
      let sameDirectionCoord;
      if (before == null || cur == null || after == null) {
        continue;
      }
      if (mathSign(cur - before) !== mathSign(after - cur)) {
        const diffInterval = [];
        if (mathSign(after - cur) === mathSign(range[1] - range[0])) {
          sameDirectionCoord = after;
          const curInRange = cur + range[1] - range[0];
          diffInterval[0] = Math.min(curInRange, (curInRange + before) / 2);
          diffInterval[1] = Math.max(curInRange, (curInRange + before) / 2);
        } else {
          sameDirectionCoord = before;
          const afterInRange = after + range[1] - range[0];
          diffInterval[0] = Math.min(cur, (afterInRange + cur) / 2);
          diffInterval[1] = Math.max(cur, (afterInRange + cur) / 2);
        }
        const sameInterval = [Math.min(cur, (sameDirectionCoord + cur) / 2), Math.max(cur, (sameDirectionCoord + cur) / 2)];
        if (
          (coordinate > sameInterval[0] && coordinate <= sameInterval[1]) ||
          (coordinate >= diffInterval[0] && coordinate <= diffInterval[1])
        ) {
          return unsortedTicks[i]?.index;
        }
      } else {
        const minValue = Math.min(before, after);
        const maxValue = Math.max(before, after);
        if (coordinate > (minValue + cur) / 2 && coordinate <= (maxValue + cur) / 2) {
          return unsortedTicks[i]?.index;
        }
      }
    }
  } else if (ticks) {
    for (let i = 0; i < len; i++) {
      const curr = ticks[i];
      const next = ticks[i + 1];
      const prev = ticks[i - 1];
      if (i === 0 && next != null && coordinate <= (curr.coordinate + next.coordinate) / 2) {
        return curr.index;
      }
      if (i === len - 1 && prev != null && coordinate > (curr.coordinate + prev.coordinate) / 2) {
        return curr.index;
      }
      if (
        i > 0 &&
        i < len - 1 &&
        prev != null &&
        next != null &&
        coordinate > (curr.coordinate + prev.coordinate) / 2 &&
        coordinate <= (curr.coordinate + next.coordinate) / 2
      ) {
        return curr.index;
      }
    }
  }
  return -1;
}

function inRangeOfSector(x, y, view) {
  const [cx, cy, innerRadius, outerRadius, startAngle0, endAngle0] = view;
  const radius = Math.sqrt((x - cx) ** 2 + (y - cy) ** 2);
  if (radius < innerRadius || radius > outerRadius || radius === 0) {
    return null;
  }
  let angle = (Math.acos((x - cx) / radius) * 180) / Math.PI;
  if (y > cy) {
    angle = 360 - angle;
  }
  const min = Math.min(Math.floor(startAngle0 / 360), Math.floor(endAngle0 / 360));
  const startAngle = startAngle0 - min * 360;
  const endAngle = endAngle0 - min * 360;
  let formatAngle = angle;
  let inRange;
  if (startAngle <= endAngle) {
    while (formatAngle > endAngle) formatAngle -= 360;
    while (formatAngle < startAngle) formatAngle += 360;
    inRange = formatAngle >= startAngle && formatAngle <= endAngle;
  } else {
    while (formatAngle > startAngle) formatAngle -= 360;
    while (formatAngle < endAngle) formatAngle += 360;
    inRange = formatAngle >= endAngle && formatAngle <= startAngle;
  }
  return inRange ? { radius, angle: formatAngle + min * 360 } : null;
}

// combineActiveProps from recharts: the tick under the pointer, and where the tooltip points.
function activeProps(hit, pointer) {
  if (!hit || !hit.ticks || hit.ticks.length === 0 || !hit.range) {
    return null;
  }
  const { axisType, polar } = hit;
  const ticks = hit.ticks.map(([index, coordinate]) => ({ index, coordinate }));
  const ordered = [...ticks].sort((a, b) => a.coordinate - b.coordinate);
  const { relativeX: x, relativeY: y } = pointer;
  if (hit.layout === "horizontal" || hit.layout === "vertical") {
    const [left, top, width, height] = hit.offset;
    if (x < left || x > left + width || y < top || y > top + height) {
      return null;
    }
    const pos = hit.layout === "horizontal" ? x : y;
    const index = calculateActiveTickIndex(pos, ordered, ticks, axisType, hit.range);
    const entry = ticks.find((t) => t.index === index);
    const coordinate = entry
      ? hit.layout === "horizontal"
        ? { x: entry.coordinate, y }
        : { x, y: entry.coordinate }
      : { x: 0, y: 0 };
    return { index, coordinate };
  }
  if (!polar) {
    return null;
  }
  const range = inRangeOfSector(x, y, polar);
  if (!range) {
    return null;
  }
  const pos = hit.layout === "centric" ? range.angle : range.radius;
  const index = calculateActiveTickIndex(pos, ordered, ticks, axisType, hit.range);
  const entry = ticks.find((t) => t.index === index);
  const [cx, cy] = polar;
  let coordinate = { x: 0, y: 0 };
  if (entry) {
    coordinate =
      hit.layout === "centric"
        ? polarToCartesian(cx, cy, range.radius, entry.coordinate)
        : polarToCartesian(cx, cy, entry.coordinate, range.angle);
  }
  return { index, coordinate };
}

function translateXY(settings, coordinate, key, offset, tooltipDimension, viewBoxStart, viewBoxDimension) {
  const position = key === "x" ? settings.positionX : settings.positionY;
  if (position != null) {
    return position;
  }
  const allowEscape = key === "x" ? settings.allowEscapeX : settings.allowEscapeY;
  const reverse = key === "x" ? settings.reverseX : settings.reverseY;
  const negative = coordinate[key] - tooltipDimension - (offset > 0 ? offset : 0);
  const positive = coordinate[key] + offset;
  if (allowEscape) {
    return reverse ? negative : positive;
  }
  if (reverse) {
    if (negative < viewBoxStart) {
      return Math.max(positive, viewBoxStart);
    }
    return Math.max(negative, viewBoxStart);
  }
  if (positive + tooltipDimension > viewBoxStart + viewBoxDimension) {
    return Math.max(negative, viewBoxStart);
  }
  return Math.max(positive, viewBoxStart);
}

const TOOLTIP_CLASSES = [
  "recharts-tooltip-wrapper-right",
  "recharts-tooltip-wrapper-left",
  "recharts-tooltip-wrapper-bottom",
  "recharts-tooltip-wrapper-top",
];

// recharts animates by re-rendering every frame; here C# renders each shape's target once, with a data-anim
// description, and the browser interpolates toward it from what it last drew, or the first time from recharts' entry
// state (bars grow from their base, lines draw along their length, areas wipe in, sectors sweep, radars grow out).
// Easing is recharts' (configBezier, configSpring); the paths are recharts' Rectangle, Sector and Polygon, and d3-shape's
// curves (ISC, Copyright 2010-2023 Mike Bostock).

const ACCURACY = 1e-4;
const BEZIERS = {
  linear: [0, 0, 1, 1],
  ease: [0.25, 0.1, 0.25, 1],
  "ease-in": [0.42, 0, 1, 1],
  "ease-out": [0.42, 0, 0.58, 1],
  "ease-in-out": [0, 0, 0.58, 1],
};

function bezierEasing([x1, y1, x2, y2]) {
  const factor = (c1, c2) => [0, 3 * c1, 3 * c2 - 6 * c1, 3 * c1 - 3 * c2 + 1];
  const evaluate = (p, t) => p.reduce((sum, c, i) => sum + c * t ** i, 0);
  const px = factor(x1, x2);
  const py = factor(y1, y2);
  const dpx = [...px.map((c, i) => c * i).slice(1), 0];
  return (input) => {
    const t = input > 1 ? 1 : input;
    let x = t;
    for (let i = 0; i < 8; ++i) {
      const evalT = evaluate(px, x) - t;
      const derVal = evaluate(dpx, x);
      if (Math.abs(evalT - t) < ACCURACY || derVal < ACCURACY) {
        return evaluate(py, x);
      }
      x = Math.min(1, Math.max(0, x - evalT / derVal));
    }
    return evaluate(py, x);
  };
}

// configSpring (stiffness 100, damping 8, 17ms steps), run to rest as a progress table.
function springEasing() {
  const values = [0];
  let x = 0;
  let v = 0;
  for (let i = 0; i < 2000; i++) {
    const newV = v + ((-(x - 1) * 100 - v * 8) * 17) / 1000;
    const newX = (v * 17) / 1000 + x;
    if (Math.abs(newX - 1) < ACCURACY && Math.abs(newV) < ACCURACY) {
      values.push(1);
      break;
    }
    x = newX;
    v = newV;
    values.push(x);
  }
  const ease = (t) => {
    const position = Math.min(1, Math.max(0, t)) * (values.length - 1);
    const i = Math.floor(position);
    return i >= values.length - 1 ? 1 : values[i] + (values[i + 1] - values[i]) * (position - i);
  };
  return { ease, duration: (values.length - 1) * 17 };
}

function round4(value) {
  const rounded = Math.round(value * 1e4) / 1e4;
  return Object.is(rounded, -0) ? 0 : rounded;
}

// interpolate from recharts: rounds to four decimals.
function lerp(start, end, t) {
  return typeof start === "number" && typeof end === "number" ? round4(start + t * (end - start)) : end;
}

function percentValue(value, total, fallback = 0, validate = false) {
  if (typeof value !== "number" && typeof value !== "string") {
    return fallback;
  }
  let v;
  if (typeof value === "string" && value.indexOf("%") === value.length - 1) {
    v = (total * parseFloat(value.slice(0, -1))) / 100;
  } else {
    v = +value;
  }
  if (Number.isNaN(v)) {
    v = fallback;
  }
  if (validate && v > total) {
    v = total;
  }
  return v;
}

// recharts' getRectanglePath.
function rectanglePath(x, y, width, height, radius) {
  const R = round4;
  const w = R(width);
  const h = R(height);
  const maxRadius = Math.min(Math.abs(w) / 2, Math.abs(h) / 2);
  const ySign = h >= 0 ? 1 : -1;
  const xSign = w >= 0 ? 1 : -1;
  const clockWise = (h >= 0 && w >= 0) || (h < 0 && w < 0) ? 1 : 0;
  if (maxRadius > 0 && Array.isArray(radius)) {
    const r = [0, 1, 2, 3].map((i) => Math.min(radius[i] ?? 0, maxRadius));
    let path = `M${R(x)},${R(y + ySign * r[0])}`;
    if (r[0] > 0) path += `A ${R(r[0])},${R(r[0])},0,0,${clockWise},${R(x + xSign * r[0])},${R(y)}`;
    path += `L ${R(x + width - xSign * r[1])},${R(y)}`;
    if (r[1] > 0) path += `A ${R(r[1])},${R(r[1])},0,0,${clockWise},\n        ${R(x + width)},${R(y + ySign * r[1])}`;
    path += `L ${R(x + width)},${R(y + height - ySign * r[2])}`;
    if (r[2] > 0) path += `A ${R(r[2])},${R(r[2])},0,0,${clockWise},\n        ${R(x + width - xSign * r[2])},${R(y + height)}`;
    path += `L ${R(x + xSign * r[3])},${R(y + height)}`;
    if (r[3] > 0) path += `A ${R(r[3])},${R(r[3])},0,0,${clockWise},\n        ${R(x)},${R(y + height - ySign * r[3])}`;
    return path + "Z";
  }
  if (maxRadius > 0 && typeof radius === "number" && radius > 0) {
    const nr = Math.min(maxRadius, radius);
    return (
      `M ${R(x)},${R(y + ySign * nr)}\n            A ${R(nr)},${R(nr)},0,0,${clockWise},${R(x + xSign * nr)},${R(y)}\n` +
      `            L ${R(x + width - xSign * nr)},${R(y)}\n            A ${R(nr)},${R(nr)},0,0,${clockWise},${R(x + width)},${R(y + ySign * nr)}\n` +
      `            L ${R(x + width)},${R(y + height - ySign * nr)}\n            A ${R(nr)},${R(nr)},0,0,${clockWise},${R(x + width - xSign * nr)},${R(y + height)}\n` +
      `            L ${R(x + xSign * nr)},${R(y + height)}\n            A ${R(nr)},${R(nr)},0,0,${clockWise},${R(x)},${R(y + height - ySign * nr)} Z`
    );
  }
  return `M ${R(x)},${R(y)} h ${R(width)} v ${R(height)} h ${R(-width)} Z`;
}

// Sector paths from recharts.
function sectorPath(cx, cy, innerRadius, outerRadius, startAngle, endAngle, cornerRadius, forceCornerRadius, cornerIsExternal) {
  if (outerRadius < innerRadius || startAngle === endAngle) {
    return null;
  }
  const R = round4;
  const P = (p) => `${R(p.x)},${R(p.y)}`;
  const plain = () => {
    const sign = mathSign(endAngle - startAngle);
    const angle = sign * Math.min(Math.abs(endAngle - startAngle), 359.999);
    const tempEnd = startAngle + angle;
    const large = +(Math.abs(angle) > 180);
    let path =
      `M ${P(polarToCartesian(cx, cy, outerRadius, startAngle))}\n    A ${R(outerRadius)},${R(outerRadius)},0,\n    ${large},${+(startAngle > tempEnd)},\n` +
      `    ${P(polarToCartesian(cx, cy, outerRadius, tempEnd))}\n  `;
    if (innerRadius > 0) {
      path +=
        `L ${P(polarToCartesian(cx, cy, innerRadius, tempEnd))}\n            A ${R(innerRadius)},${R(innerRadius)},0,\n            ${large},${+(startAngle <= tempEnd)},\n` +
        `            ${P(polarToCartesian(cx, cy, innerRadius, startAngle))} Z`;
    } else {
      path += `L ${R(cx)},${R(cy)} Z`;
    }
    return path;
  };
  const deltaRadius = outerRadius - innerRadius;
  const cr = percentValue(cornerRadius, deltaRadius, 0, true);
  if (!(cr > 0 && Math.abs(startAngle - endAngle) < 360)) {
    return plain();
  }
  const corner = Math.min(cr, deltaRadius / 2);
  const tangent = (radius, angle, sign, isExternal) => {
    const centerRadius = corner * (isExternal ? 1 : -1) + radius;
    const theta = Math.asin(corner / centerRadius) / RADIAN;
    const centerAngle = cornerIsExternal ? angle : angle + sign * theta;
    const circleTangency = polarToCartesian(cx, cy, radius, centerAngle);
    const lineTangency = polarToCartesian(cx, cy, centerRadius * Math.cos(theta * RADIAN), cornerIsExternal ? angle - sign * theta : angle);
    return { circleTangency, lineTangency, theta };
  };
  const sign = mathSign(endAngle - startAngle);
  const so = tangent(outerRadius, startAngle, sign, false);
  const eo = tangent(outerRadius, endAngle, -sign, false);
  const outerArcAngle = cornerIsExternal ? Math.abs(startAngle - endAngle) : Math.abs(startAngle - endAngle) - so.theta - eo.theta;
  if (outerArcAngle < 0) {
    if (forceCornerRadius) {
      return `M ${P(so.lineTangency)}\n        a${R(corner)},${R(corner)},0,0,1,${R(corner * 2)},0\n        a${R(corner)},${R(corner)},0,0,1,${R(-corner * 2)},0\n      `;
    }
    return plain();
  }
  const sweep = +(sign < 0);
  let path =
    `M ${P(so.lineTangency)}\n    A${R(corner)},${R(corner)},0,0,${sweep},${P(so.circleTangency)}\n` +
    `    A${R(outerRadius)},${R(outerRadius)},0,${+(outerArcAngle > 180)},${sweep},${P(eo.circleTangency)}\n` +
    `    A${R(corner)},${R(corner)},0,0,${sweep},${P(eo.lineTangency)}\n  `;
  if (innerRadius > 0) {
    const si = tangent(innerRadius, startAngle, sign, true);
    const ei = tangent(innerRadius, endAngle, -sign, true);
    const innerArcAngle = cornerIsExternal ? Math.abs(startAngle - endAngle) : Math.abs(startAngle - endAngle) - si.theta - ei.theta;
    if (innerArcAngle < 0 && corner === 0) {
      return `${path}L${cx},${cy}Z`;
    }
    path +=
      `L${P(ei.lineTangency)}\n      A${R(corner)},${R(corner)},0,0,${sweep},${P(ei.circleTangency)}\n` +
      `      A${R(innerRadius)},${R(innerRadius)},0,${+(innerArcAngle > 180)},${+(sign > 0)},${P(si.circleTangency)}\n` +
      `      A${R(corner)},${R(corner)},0,0,${sweep},${P(si.lineTangency)}Z`;
  } else {
    path += `L${R(cx)},${R(cy)}Z`;
  }
  return path;
}

// Polygon paths from recharts.
const validPoint = (p) => p != null && Number.isFinite(p[0]) && Number.isFinite(p[1]);

function polygonPath(points, connectNulls) {
  let segments = [[]];
  for (const p of points) {
    if (validPoint(p)) {
      segments[segments.length - 1].push(p);
    } else if (segments[segments.length - 1].length > 0) {
      segments.push([]);
    }
  }
  if (validPoint(points[0])) {
    segments[segments.length - 1].push(points[0]);
  }
  if (segments[segments.length - 1].length <= 0) {
    segments = segments.slice(0, -1);
  }
  if (connectNulls) {
    segments = [segments.flat()];
  }
  const path = segments.map((seg) => seg.map((p, i) => `${i === 0 ? "M" : "L"}${round4(p[0])},${round4(p[1])}`).join("")).join("");
  return segments.length === 1 ? `${path}Z` : path;
}

function rangePolygonPath(points, baseLine, connectNulls) {
  const outer = polygonPath(points, connectNulls);
  return `${outer.slice(-1) === "Z" ? outer.slice(0, -1) : outer}L${polygonPath([...baseLine].reverse(), connectNulls).slice(1)}`;
}

// d3-shape's curves, writing to a path string.
class PathContext {
  constructor() {
    this.s = "";
    this.x0 = this.y0 = this.x1 = this.y1 = null;
  }
  moveTo(x, y) {
    this.s += `M${(this.x0 = this.x1 = +x)},${(this.y0 = this.y1 = +y)}`;
  }
  closePath() {
    if (this.x1 !== null) {
      this.x1 = this.x0;
      this.y1 = this.y0;
      this.s += "Z";
    }
  }
  lineTo(x, y) {
    this.s += `L${(this.x1 = +x)},${(this.y1 = +y)}`;
  }
  bezierCurveTo(x1, y1, x2, y2, x, y) {
    this.s += `C${+x1},${+y1},${+x2},${+y2},${(this.x1 = +x)},${(this.y1 = +y)}`;
  }
}

class ReflectContext {
  constructor(c) {
    this.c = c;
  }
  moveTo(x, y) {
    this.c.moveTo(y, x);
  }
  closePath() {
    this.c.closePath();
  }
  lineTo(x, y) {
    this.c.lineTo(y, x);
  }
  bezierCurveTo(x1, y1, x2, y2, x, y) {
    this.c.bezierCurveTo(y1, x1, y2, x2, y, x);
  }
}

class Curve {
  constructor(c) {
    this.c = c;
  }
  areaStart() {}
  areaEnd() {}
  lineStart() {}
  lineEnd() {}
  point() {}
}

class CurveLinear extends Curve {
  areaStart() {
    this._line = 0;
  }
  areaEnd() {
    this._line = NaN;
  }
  lineStart() {
    this._point = 0;
  }
  lineEnd() {
    if (this._line || (this._line !== 0 && this._point === 1)) this.c.closePath();
    this._line = 1 - this._line;
  }
  point(x, y) {
    switch (this._point) {
      case 0:
        this._point = 1;
        if (this._line) this.c.lineTo(x, y);
        else this.c.moveTo(x, y);
        break;
      case 1:
        this._point = 2;
      // falls through
      default:
        this.c.lineTo(x, y);
    }
  }
}

class CurveLinearClosed extends Curve {
  lineStart() {
    this._point = 0;
  }
  lineEnd() {
    if (this._point) this.c.closePath();
  }
  point(x, y) {
    if (this._point) {
      this.c.lineTo(x, y);
    } else {
      this._point = 1;
      this.c.moveTo(x, y);
    }
  }
}

function basisPoint(that, x, y) {
  that.c.bezierCurveTo(
    (2 * that._x0 + that._x1) / 3,
    (2 * that._y0 + that._y1) / 3,
    (that._x0 + 2 * that._x1) / 3,
    (that._y0 + 2 * that._y1) / 3,
    (that._x0 + 4 * that._x1 + x) / 6,
    (that._y0 + 4 * that._y1 + y) / 6,
  );
}

class CurveBasis extends Curve {
  areaStart() {
    this._line = 0;
  }
  areaEnd() {
    this._line = NaN;
  }
  lineStart() {
    this._x0 = this._x1 = this._y0 = this._y1 = NaN;
    this._point = 0;
  }
  lineEnd() {
    switch (this._point) {
      case 3:
        basisPoint(this, this._x1, this._y1);
      // falls through
      case 2:
        this.c.lineTo(this._x1, this._y1);
        break;
    }
    if (this._line || (this._line !== 0 && this._point === 1)) this.c.closePath();
    this._line = 1 - this._line;
  }
  point(x, y) {
    switch (this._point) {
      case 0:
        this._point = 1;
        if (this._line) this.c.lineTo(x, y);
        else this.c.moveTo(x, y);
        break;
      case 1:
        this._point = 2;
        break;
      case 2:
        this._point = 3;
        this.c.lineTo((5 * this._x0 + this._x1) / 6, (5 * this._y0 + this._y1) / 6);
      // falls through
      default:
        basisPoint(this, x, y);
    }
    this._x0 = this._x1;
    this._x1 = x;
    this._y0 = this._y1;
    this._y1 = y;
  }
}

class CurveBasisClosed extends CurveBasis {
  areaStart() {}
  areaEnd() {}
  lineStart() {
    this._x0 = this._x1 = this._x2 = this._x3 = this._x4 = NaN;
    this._y0 = this._y1 = this._y2 = this._y3 = this._y4 = NaN;
    this._point = 0;
  }
  lineEnd() {
    switch (this._point) {
      case 1:
        this.c.moveTo(this._x2, this._y2);
        this.c.closePath();
        break;
      case 2:
        this.c.moveTo((this._x2 + 2 * this._x3) / 3, (this._y2 + 2 * this._y3) / 3);
        this.c.lineTo((this._x3 + 2 * this._x2) / 3, (this._y3 + 2 * this._y2) / 3);
        this.c.closePath();
        break;
      case 3:
        this.point(this._x2, this._y2);
        this.point(this._x3, this._y3);
        this.point(this._x4, this._y4);
        break;
    }
  }
  point(x, y) {
    switch (this._point) {
      case 0:
        this._point = 1;
        this._x2 = x;
        this._y2 = y;
        break;
      case 1:
        this._point = 2;
        this._x3 = x;
        this._y3 = y;
        break;
      case 2:
        this._point = 3;
        this._x4 = x;
        this._y4 = y;
        this.c.moveTo((this._x0 + 4 * this._x1 + x) / 6, (this._y0 + 4 * this._y1 + y) / 6);
        break;
      default:
        basisPoint(this, x, y);
    }
    this._x0 = this._x1;
    this._x1 = x;
    this._y0 = this._y1;
    this._y1 = y;
  }
}

class CurveBasisOpen extends CurveBasis {
  lineEnd() {
    if (this._line || (this._line !== 0 && this._point === 3)) this.c.closePath();
    this._line = 1 - this._line;
  }
  point(x, y) {
    switch (this._point) {
      case 0:
        this._point = 1;
        break;
      case 1:
        this._point = 2;
        break;
      case 2: {
        this._point = 3;
        const x0 = (this._x0 + 4 * this._x1 + x) / 6;
        const y0 = (this._y0 + 4 * this._y1 + y) / 6;
        if (this._line) this.c.lineTo(x0, y0);
        else this.c.moveTo(x0, y0);
        break;
      }
      case 3:
        this._point = 4;
      // falls through
      default:
        basisPoint(this, x, y);
    }
    this._x0 = this._x1;
    this._x1 = x;
    this._y0 = this._y1;
    this._y1 = y;
  }
}

class CurveBump extends CurveLinear {
  constructor(c, alongX) {
    super(c);
    this.alongX = alongX;
  }
  point(x, y) {
    switch (this._point) {
      case 0:
        this._point = 1;
        if (this._line) this.c.lineTo(x, y);
        else this.c.moveTo(x, y);
        break;
      case 1:
        this._point = 2;
      // falls through
      default:
        if (this.alongX) {
          this._x0 = (this._x0 + x) / 2;
          this.c.bezierCurveTo(this._x0, this._y0, this._x0, y, x, y);
        } else {
          this._y0 = (this._y0 + y) / 2;
          this.c.bezierCurveTo(this._x0, this._y0, x, this._y0, x, y);
        }
    }
    this._x0 = x;
    this._y0 = y;
  }
}

const curveSign = (x) => (x < 0 ? -1 : 1);

function slope3(that, x2, y2) {
  const h0 = that._x1 - that._x0;
  const h1 = x2 - that._x1;
  const s0 = (that._y1 - that._y0) / (h0 || (h1 < 0 && -0));
  const s1 = (y2 - that._y1) / (h1 || (h0 < 0 && -0));
  const p = (s0 * h1 + s1 * h0) / (h0 + h1);
  return (curveSign(s0) + curveSign(s1)) * Math.min(Math.abs(s0), Math.abs(s1), 0.5 * Math.abs(p)) || 0;
}

function slope2(that, t) {
  const h = that._x1 - that._x0;
  return h ? ((3 * (that._y1 - that._y0)) / h - t) / 2 : t;
}

function hermite(that, t0, t1) {
  const dx = (that._x1 - that._x0) / 3;
  that.c.bezierCurveTo(that._x0 + dx, that._y0 + dx * t0, that._x1 - dx, that._y1 - dx * t1, that._x1, that._y1);
}

// monotoneX, or monotoneY (which runs monotoneX on reflected points).
class CurveMonotone extends Curve {
  constructor(c, reflect) {
    super(reflect ? new ReflectContext(c) : c);
    this.reflect = reflect;
  }
  areaStart() {
    this._line = 0;
  }
  areaEnd() {
    this._line = NaN;
  }
  lineStart() {
    this._x0 = this._x1 = this._y0 = this._y1 = this._t0 = NaN;
    this._point = 0;
  }
  lineEnd() {
    switch (this._point) {
      case 2:
        this.c.lineTo(this._x1, this._y1);
        break;
      case 3:
        hermite(this, this._t0, slope2(this, this._t0));
        break;
    }
    if (this._line || (this._line !== 0 && this._point === 1)) this.c.closePath();
    this._line = 1 - this._line;
  }
  point(px, py) {
    const x = this.reflect ? py : px;
    const y = this.reflect ? px : py;
    let t1 = NaN;
    if (x === this._x1 && y === this._y1) return;
    switch (this._point) {
      case 0:
        this._point = 1;
        if (this._line) this.c.lineTo(x, y);
        else this.c.moveTo(x, y);
        break;
      case 1:
        this._point = 2;
        break;
      case 2:
        this._point = 3;
        t1 = slope3(this, x, y);
        hermite(this, slope2(this, t1), t1);
        break;
      default:
        t1 = slope3(this, x, y);
        hermite(this, this._t0, t1);
    }
    this._x0 = this._x1;
    this._x1 = x;
    this._y0 = this._y1;
    this._y1 = y;
    this._t0 = t1;
  }
}

function controlPoints(values) {
  const n = values.length - 1;
  const a = new Array(n);
  const b = new Array(n);
  const r = new Array(n);
  a[0] = 0;
  b[0] = 2;
  r[0] = values[0] + 2 * values[1];
  for (let i = 1; i < n - 1; ++i) {
    a[i] = 1;
    b[i] = 4;
    r[i] = 4 * values[i] + 2 * values[i + 1];
  }
  a[n - 1] = 2;
  b[n - 1] = 7;
  r[n - 1] = 8 * values[n - 1] + values[n];
  for (let i = 1; i < n; ++i) {
    const m = a[i] / b[i - 1];
    b[i] -= m;
    r[i] -= m * r[i - 1];
  }
  a[n - 1] = r[n - 1] / b[n - 1];
  for (let i = n - 2; i >= 0; --i) a[i] = (r[i] - a[i + 1]) / b[i];
  b[n - 1] = (values[n] + a[n - 1]) / 2;
  for (let i = 0; i < n - 1; ++i) b[i] = 2 * values[i + 1] - a[i + 1];
  return [a, b];
}

class CurveNatural extends Curve {
  areaStart() {
    this._line = 0;
  }
  areaEnd() {
    this._line = NaN;
  }
  lineStart() {
    this._x = [];
    this._y = [];
  }
  lineEnd() {
    const x = this._x;
    const y = this._y;
    const n = x.length;
    if (n) {
      if (this._line) this.c.lineTo(x[0], y[0]);
      else this.c.moveTo(x[0], y[0]);
      if (n === 2) {
        this.c.lineTo(x[1], y[1]);
      } else {
        const px = controlPoints(x);
        const py = controlPoints(y);
        for (let i0 = 0, i1 = 1; i1 < n; ++i0, ++i1) {
          this.c.bezierCurveTo(px[0][i0], py[0][i0], px[1][i0], py[1][i0], x[i1], y[i1]);
        }
      }
    }
    if (this._line || (this._line !== 0 && n === 1)) this.c.closePath();
    this._line = 1 - this._line;
    this._x = this._y = null;
  }
  point(x, y) {
    this._x.push(+x);
    this._y.push(+y);
  }
}

class CurveStep extends Curve {
  constructor(c, t) {
    super(c);
    this._t = t;
  }
  areaStart() {
    this._line = 0;
  }
  areaEnd() {
    this._line = NaN;
  }
  lineStart() {
    this._x = this._y = NaN;
    this._point = 0;
  }
  lineEnd() {
    if (0 < this._t && this._t < 1 && this._point === 2) this.c.lineTo(this._x, this._y);
    if (this._line || (this._line !== 0 && this._point === 1)) this.c.closePath();
    if (this._line >= 0) {
      this._t = 1 - this._t;
      this._line = 1 - this._line;
    }
  }
  point(x, y) {
    switch (this._point) {
      case 0:
        this._point = 1;
        if (this._line) this.c.lineTo(x, y);
        else this.c.moveTo(x, y);
        break;
      case 1:
        this._point = 2;
      // falls through
      default:
        if (this._t <= 0) {
          this.c.lineTo(this._x, y);
          this.c.lineTo(x, y);
        } else {
          const x1 = this._x * (1 - this._t) + x * this._t;
          this.c.lineTo(x1, this._y);
          this.c.lineTo(x1, y);
        }
    }
    this._x = x;
    this._y = y;
  }
}

// getCurveFactory from recharts: monotone and bump pick X or Y by the layout.
function curveFor(type, layout, context) {
  const vertical = layout === "v";
  switch (type) {
    case "Basis":
      return new CurveBasis(context);
    case "BasisClosed":
      return new CurveBasisClosed(context);
    case "BasisOpen":
      return new CurveBasisOpen(context);
    case "BumpX":
      return new CurveBump(context, true);
    case "BumpY":
      return new CurveBump(context, false);
    case "Bump":
      return new CurveBump(context, !vertical);
    case "LinearClosed":
      return new CurveLinearClosed(context);
    case "MonotoneX":
      return new CurveMonotone(context, false);
    case "MonotoneY":
      return new CurveMonotone(context, true);
    case "Monotone":
      return new CurveMonotone(context, vertical);
    case "Natural":
      return new CurveNatural(context);
    case "Step":
      return new CurveStep(context, 0.5);
    case "StepBefore":
      return new CurveStep(context, 0);
    case "StepAfter":
      return new CurveStep(context, 1);
    default:
      return new CurveLinear(context);
  }
}

// d3's line(): breaks at missing points.
function linePath(points, type, layout, connectNulls) {
  const ctx = new PathContext();
  const curve = curveFor(type, layout, ctx);
  const data = connectNulls ? points.filter(validPoint) : points;
  let defined0 = false;
  for (let i = 0; i <= data.length; i++) {
    const defined = i < data.length && validPoint(data[i]);
    if (defined !== defined0) {
      defined0 = defined;
      if (defined) curve.lineStart();
      else curve.lineEnd();
    }
    if (defined0) curve.point(data[i][0], data[i][1]);
  }
  return ctx.s || null;
}

// d3's area(): down to a number, or back along a baseline of points (a recharts Curve with a baseLine).
function areaPath(points, base, type, layout, connectNulls) {
  const ctx = new PathContext();
  const curve = curveFor(type, layout, ctx);
  const vertical = layout === "v";
  const ranged = Array.isArray(base);
  let rows = points.map((p, i) => ({ p, b: ranged ? base[i] : null }));
  const defined = (r) => validPoint(r.p) && (!ranged || validPoint(r.b));
  if (connectNulls) rows = rows.filter(defined);
  const x0z = [];
  const y0z = [];
  let defined0 = false;
  let j = 0;
  for (let i = 0; i <= rows.length; i++) {
    const isDefined = i < rows.length && defined(rows[i]);
    if (isDefined !== defined0) {
      defined0 = isDefined;
      if (isDefined) {
        j = i;
        curve.areaStart();
        curve.lineStart();
      } else {
        curve.lineEnd();
        curve.lineStart();
        for (let k = i - 1; k >= j; --k) curve.point(x0z[k], y0z[k]);
        curve.lineEnd();
        curve.areaEnd();
      }
    }
    if (defined0) {
      const { p, b } = rows[i];
      if (vertical) {
        x0z[i] = ranged ? b[0] : base;
        y0z[i] = p[1];
      } else {
        x0z[i] = p[0];
        y0z[i] = ranged ? b[1] : base;
      }
      curve.point(p[0], p[1]);
    }
  }
  return ctx.s || null;
}

// The stroke-dasharray recharts animates for a line with a dash pattern of its own.
function patternDasharray(length, totalLength, pattern) {
  const lines = `${pattern}`.split(/[,\s]+/).map((n) => parseFloat(n));
  const lineLength = lines.reduce((a, b) => a + b, 0);
  if (!lineLength) {
    return `${length}px ${totalLength}px`;
  }
  const count = Math.floor(length / lineLength);
  const remainLength = length % lineLength;
  let remainLines = [];
  for (let i = 0, sum = 0; i < lines.length; sum += lines[i], ++i) {
    if (sum + lines[i] > remainLength) {
      remainLines = [...lines.slice(0, i), remainLength - sum];
      break;
    }
  }
  const unit = lines.length % 2 !== 0 ? [...lines, 0] : lines;
  const repeated = [];
  for (let i = 0; i < count; i++) repeated.push(...unit);
  const empty = remainLines.length % 2 === 0 ? [0, totalLength] : [totalLength];
  return [...repeated, ...remainLines, ...empty].map((l) => `${l}px`).join(", ");
}

const sameJson = (a, b) => JSON.stringify(a) === JSON.stringify(b);

const stepPoint = (prev, entry, t) => (validPoint(prev) && validPoint(entry) ? [lerp(prev[0], entry[0], t), lerp(prev[1], entry[1], t)] : entry);

class Animator {
  constructor(root) {
    this.root = root;
    this.shown = new Map();
    this.longest = new Map();
    this.running = new Map();
    this.frame = 0;
  }

  // New or changed descriptions in the DOM Blazor just updated: their first frame is drawn before the browser paints.
  scan(nodes) {
    const roots = nodes ?? [this.root];
    const elements = new Set();
    const labels = new Set();
    for (const node of roots) {
      if (node.nodeType !== 1) continue;
      if (node.hasAttribute("data-anim")) elements.add(node);
      if (node.hasAttribute("data-anim-labels")) labels.add(node);
      node.querySelectorAll("[data-anim]").forEach((e) => elements.add(e));
      node.querySelectorAll("[data-anim-labels]").forEach((g) => labels.add(g));
    }
    for (const el of elements) {
      const text = el.getAttribute("data-anim");
      if (!text || el.__anim === text) continue;
      el.__anim = text;
      let description;
      try {
        description = JSON.parse(text);
      } catch {
        continue; // A description that doesn't parse leaves the shape as C# drew it.
      }
      this.start(el, description);
    }
    for (const g of labels) this.showLabels(g.getAttribute("data-anim-labels"), g);
  }

  // A series' labels stay hidden while it animates, as recharts shows them only once it's done.
  showLabels(series, only) {
    if (!series) return;
    let busy = false;
    for (const a of this.running.values()) {
      if (a.series === series) {
        busy = true;
        break;
      }
    }
    const groups = only ? [only] : this.root.querySelectorAll(`[data-anim-labels="${CSS.escape(series)}"]`);
    const visibility = busy ? "hidden" : "";
    groups.forEach((g) => {
      if (g.style.visibility !== visibility) g.style.visibility = visibility;
    });
  }

  start(el, a) {
    // A shape Blazor re-created where it already was (a bar moving to the active layer) has nothing to animate.
    const key = `${a.k}|${a.id}`;
    if (!this.running.has(key) && this.settled(a)) return;
    const timing = a.e === "spring" ? springEasing() : { ease: bezierEasing(BEZIERS[a.e] ?? BEZIERS.ease), duration: a.d };
    const apply = this.prepare(el, a);
    if (!apply) return;
    apply.el = el;
    this.running.set(key, { series: a.s, apply, ease: timing.ease, duration: timing.duration, begin: a.bg || 0, start: null });
    apply(0);
    this.showLabels(a.s);
    if (!this.frame) this.frame = requestAnimationFrame(() => this.tick());
  }

  settled(a) {
    const prev = this.shown.get(`${a.k}|${a.id}`);
    if (prev === undefined) return false;
    switch (a.k) {
      case "rect":
        return sameJson(prev, a.g);
      case "sector":
        return sameJson(prev, [a.g[4], a.g[5]]);
      case "pt":
        return sameJson(prev, a.p);
      case "line":
        return sameJson(prev, a.p);
      case "area":
      case "radar":
        return sameJson(prev.p, a.p) && sameJson(prev.b, a.b);
      case "pie": {
        let cur = a.g[0] ? a.g[0][5] : 0;
        const angles = a.g.map(([, , , , , sa, ea, pad], n) => {
          const start = cur + (n > 0 ? pad : 0);
          cur = start + (ea - sa);
          return [start, cur];
        });
        return sameJson(prev.map((p) => p.map(round4)), angles.map((p) => p.map(round4)));
      }
      default:
        return false;
    }
  }

  tick() {
    // The frame's own timestamp is when it began, which a busy main thread leaves far behind: time from now instead.
    const now = performance.now();
    this.frame = 0;
    const finished = new Set();
    for (const [key, anim] of this.running) {
      if (!anim.apply.el.isConnected) {
        this.running.delete(key);
        finished.add(anim.series);
        continue;
      }
      // The clock starts at the first frame, as recharts' does: a busy main thread before it doesn't eat the animation.
      anim.start ??= now + anim.begin;
      const elapsed = now - anim.start;
      if (elapsed <= 0) continue;
      const done = elapsed >= anim.duration;
      anim.apply(done ? 1 : anim.ease(elapsed / anim.duration));
      if (done) {
        this.running.delete(key);
        finished.add(anim.series);
      }
    }
    for (const series of finished) this.showLabels(series);
    if (this.running.size) this.frame = requestAnimationFrame(() => this.tick());
  }

  // The function that draws a shape at progress t (0–1), from what was last shown (or its entry) to the target C# drew.
  prepare(el, a) {
    const shown = this.shown;
    const key = `${a.k}|${a.id}`;
    const prev = shown.get(key);
    switch (a.k) {
      case "rect": {
        const finalD = el.getAttribute("d");
        const [x, y, w, h] = a.g;
        const from = prev ?? (a.v ? [a.b, y, 0, h] : [x, a.b, w, 0]);
        return (t) => {
          if (t >= 1) {
            el.setAttribute("d", finalD);
            shown.set(key, a.g);
            return;
          }
          const cur = [lerp(from[0], x, t), lerp(from[1], y, t), lerp(from[2], w, t), lerp(from[3], h, t)];
          el.setAttribute("d", rectanglePath(cur[0], cur[1], cur[2], cur[3], a.r));
          if (t > 0) shown.set(key, cur);
        };
      }
      case "sector": {
        const finalD = el.getAttribute("d");
        const [cx, cy, ir, or, sa, ea] = a.g;
        const from = prev ?? [sa, sa];
        return (t) => {
          if (t >= 1) {
            el.setAttribute("d", finalD);
            shown.set(key, [sa, ea]);
            return;
          }
          const cur = [lerp(from[0], sa, t), lerp(from[1], ea, t)];
          el.setAttribute("d", sectorPath(cx, cy, ir, or, cur[0], cur[1], a.r, a.f, a.x) ?? "");
          if (t > 0) shown.set(key, cur);
        };
      }
      case "pie": {
        const paths = new Map();
        el.querySelectorAll("path").forEach((p) => {
          const index = p.closest("[data-recharts-item-index]")?.getAttribute("data-recharts-item-index") ?? p.getAttribute("data-recharts-item-index");
          if (index !== null && !paths.has(Number(index))) paths.set(Number(index), { el: p, d: p.getAttribute("d") });
        });
        return (t) => {
          let cur = a.g[0] ? a.g[0][5] : 0;
          const step = [];
          a.g.forEach(([i, cx, cy, ir, or, sa, ea, pad], n) => {
            const padding = n > 0 ? pad : 0;
            const p = prev?.[n];
            const angle = p ? lerp(p[1] - p[0], ea - sa, t) : lerp(0, ea - sa, t);
            const start = cur + padding;
            const end = cur + angle + padding;
            step.push([start, end]);
            cur = end;
            const path = paths.get(i);
            if (path) path.el.setAttribute("d", t >= 1 ? path.d : (sectorPath(cx, cy, ir, or, start, end, a.r, false, false) ?? ""));
          });
          if (t > 0) shown.set(key, step);
        };
      }
      case "line": {
        const finalD = el.getAttribute("d");
        const total = typeof el.getTotalLength === "function" ? el.getTotalLength() : 0;
        const startingPoint = prev ? (this.longest.get(key) ?? 0) : 0;
        const factor = prev ? prev.length / a.p.length : 0;
        const { w: width, h: height } = a;
        return (t) => {
          let points = a.p;
          if (prev && t < 1) {
            points = a.p.map((entry, i) => {
              const from = prev[Math.floor(i * factor)];
              if (from) return stepPoint(from, entry, t);
              return a.a && validPoint(entry) ? [lerp(width * 2, entry[0], t), lerp(height / 2, entry[1], t)] : entry;
            });
            el.setAttribute("d", linePath(points, a.c, a.l, a.n) ?? "");
          } else if (prev) {
            el.setAttribute("d", finalD);
          }
          const length = Math.min(lerp(startingPoint, total + startingPoint, t), total);
          el.setAttribute("stroke-dasharray", a.da ? patternDasharray(length, total, a.da) : `${length}px ${total}px`);
          if (t > 0 && total > 0) {
            shown.set(key, points);
            this.longest.set(key, Math.max(this.longest.get(key) ?? 0, length));
          }
        };
      }
      case "area": {
        const fill = el.querySelector(".recharts-area-area");
        const curves = [...el.querySelectorAll(".recharts-area-curve")];
        const paths = [fill, ...curves];
        const finals = paths.map((p) => p?.getAttribute("d"));
        if (!prev) {
          // The entry opens the clip rect along the category axis, as recharts does.
          const rect = el.getElementsByTagName("clipPath")[0]?.querySelector("rect");
          if (!rect) {
            shown.set(key, { p: a.p, b: a.b });
            return null;
          }
          const original = ["x", "y", "width", "height"].map((n) => rect.getAttribute(n));
          const first = a.p[0];
          const last = a.p[a.p.length - 1];
          return (t) => {
            if (t >= 1 || !first || !last) {
              ["x", "y", "width", "height"].forEach((n, i) => rect.setAttribute(n, original[i]));
            } else if (a.l === "v") {
              const height = t * Math.abs(first[1] - last[1]);
              rect.setAttribute("y", first[1] < last[1] ? first[1] : first[1] - height);
              rect.setAttribute("height", Math.floor(height));
            } else {
              const width = t * Math.abs(first[0] - last[0]);
              rect.setAttribute("x", first[0] < last[0] ? first[0] : first[0] - width);
              rect.setAttribute("width", width);
            }
            if (t > 0) shown.set(key, { p: a.p, b: a.b });
          };
        }
        const factor = prev.p.length / a.p.length;
        return (t) => {
          if (t >= 1) {
            paths.forEach((p, i) => p && finals[i] != null && p.setAttribute("d", finals[i]));
            shown.set(key, { p: a.p, b: a.b });
            return;
          }
          const points = a.p.map((entry, i) => stepPoint(prev.p[Math.floor(i * factor)], entry, t));
          let base;
          if (Array.isArray(a.b)) {
            base = a.b.map((entry, i) => stepPoint(Array.isArray(prev.b) ? prev.b[Math.floor(i * factor)] : null, entry, t));
          } else {
            base = lerp(typeof prev.b === "number" ? prev.b : 0, a.b, t);
          }
          fill?.setAttribute("d", areaPath(points, base, a.c, a.l, a.n) ?? "");
          curves[0]?.setAttribute("d", linePath(points, a.c, a.l, a.n) ?? "");
          if (curves[1] && Array.isArray(base)) curves[1].setAttribute("d", linePath(base, a.c, a.l, a.n) ?? "");
          if (t > 0) shown.set(key, { p: points, b: base });
        };
      }
      case "radar": {
        const single = el.querySelector("path.recharts-polygon");
        const paths = [...el.querySelectorAll(".recharts-polygon > path")];
        const finals = single ? [single.getAttribute("d")] : paths.map((p) => p.getAttribute("d"));
        // Entry grows each point out from the middle; an update moves it from where it was.
        const step = (target, previous, t) => {
          if (!target) return null;
          const factor = previous ? previous.length / target.length : 0;
          return target.map((p, i) => {
            const from = previous?.[Math.floor(i * factor)];
            return from ? [lerp(from[0], p[0], t), lerp(from[1], p[1], t)] : [lerp(p[2], p[0], t), lerp(p[3], p[1], t)];
          });
        };
        return (t) => {
          if (t >= 1) {
            if (single) single.setAttribute("d", finals[0]);
            else paths.forEach((p, i) => p.setAttribute("d", finals[i]));
            shown.set(key, { p: a.p, b: a.b });
            return;
          }
          const points = step(a.p, prev?.p, t);
          const base = step(a.b, prev?.b, t);
          if (single) {
            single.setAttribute("d", polygonPath(points, a.n));
          } else if (base) {
            paths[0]?.setAttribute("d", rangePolygonPath(points, base, a.n));
            paths[1]?.setAttribute("d", polygonPath(points, a.n));
            paths[2]?.setAttribute("d", polygonPath(base, a.n));
          }
          if (t > 0) shown.set(key, { p: points, b: base });
        };
      }
      case "pt": {
        const from = prev ?? a.o;
        if (!from) {
          shown.set(key, a.p);
          return null;
        }
        return (t) => {
          const cur = t >= 1 ? a.p : stepPoint(from, a.p, t);
          el.setAttribute("cx", cur[0]);
          el.setAttribute("cy", cur[1]);
          if (t > 0) shown.set(key, cur);
        };
      }
      default:
        return null;
    }
  }

  dispose() {
    if (this.frame) cancelAnimationFrame(this.frame);
    this.running.clear();
  }
}

class ChartController {
  constructor(wrapper, dotnet) {
    this.wrapper = wrapper;
    this.dotnet = dotnet;
    this.hit = null;
    this.tooltip = null;
    this.axisIndex = null;
    this.item = null;
    this.live = null;
    this.dismissedAt = null;
    this.legendElement = null;
    this.legendSize = null;
    this.tooltipElement = null;
    this.frame = 0;
    this.pendingPointer = null;
    this.disposed = false;

    this.onMouseMove = (e) => this.queuePointer(e.clientX, e.clientY, e.target, false);
    this.onTouchMove = (e) => {
      const touch = e.touches?.[0];
      if (touch) {
        this.queuePointer(touch.clientX, touch.clientY, document.elementFromPoint(touch.clientX, touch.clientY), false);
      }
    };
    this.onMouseLeave = () => this.leave();
    this.onClick = (e) => this.handlePointer(e.clientX, e.clientY, e.target, true);
    this.onKeyDown = (e) => {
      if (e.key === "ArrowRight" || e.key === "ArrowLeft" || e.key === "Enter") {
        this.invoke("Keyboard", e.key);
      }
    };
    this.onFocusIn = () => this.invoke("Keyboard", "focus");
    this.onFocusOut = () => this.invoke("Keyboard", "blur");
    this.onEscape = (e) => {
      if (e.key === "Escape" && this.tooltipElement) {
        this.dismissedAt = this.currentCoordinate();
        this.tooltipElement.style.visibility = "hidden";
      }
    };

    wrapper.addEventListener("mousemove", this.onMouseMove);
    wrapper.addEventListener("mouseleave", this.onMouseLeave);
    wrapper.addEventListener("click", this.onClick);
    wrapper.addEventListener("touchmove", this.onTouchMove, { passive: true });
    wrapper.addEventListener("touchend", this.onMouseLeave);
    wrapper.addEventListener("keydown", this.onKeyDown);
    wrapper.addEventListener("focusin", this.onFocusIn);
    wrapper.addEventListener("focusout", this.onFocusOut);
    document.addEventListener("keydown", this.onEscape);

    this.resizeObserver = new ResizeObserver(() => {
      this.reportLegend();
      this.placeTooltip();
    });
    this.animator = new Animator(wrapper);
    this.mutationObserver = new MutationObserver((records) => {
      const nodes = [];
      for (const record of records) {
        if (record.type === "childList") record.addedNodes.forEach((n) => nodes.push(n));
        else if (record.attributeName === "data-anim" || record.attributeName === "data-anim-labels") nodes.push(record.target);
      }
      if (nodes.length) this.animator.scan(nodes);
      this.attach();
      this.placeTooltip();
    });
    this.mutationObserver.observe(wrapper, {
      subtree: true,
      childList: true,
      attributes: true,
      attributeFilter: ["data-x", "data-y", "data-active", "data-pointer", "style", "class", "data-anim", "data-anim-labels"],
    });
    this.attach();
  }

  invoke(method, ...args) {
    if (this.disposed) {
      return;
    }
    this.dotnet.invokeMethodAsync(method, ...args).catch(() => {});
  }

  // noinspection JSUnusedGlobalSymbols
  prefersReducedMotion() {
    return typeof window.matchMedia === "function" && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  }

  // Keeps the observers on the current tooltip and legend elements (Blazor may replace them).
  attach() {
    const tooltip = this.wrapper.querySelector(":scope > [data-recharts-tooltip]");
    if (tooltip !== this.tooltipElement) {
      if (this.tooltipElement) {
        this.resizeObserver.unobserve(this.tooltipElement);
      }
      this.tooltipElement = tooltip;
      if (tooltip) {
        this.resizeObserver.observe(tooltip);
      }
    }
    const legend = this.wrapper.querySelector(":scope > .recharts-legend-wrapper");
    if (legend !== this.legendElement) {
      if (this.legendElement) {
        this.resizeObserver.unobserve(this.legendElement);
      }
      this.legendElement = legend;
      if (legend) {
        this.resizeObserver.observe(legend);
      } else if (this.legendSize) {
        this.legendSize = null;
        this.invoke("LegendSize", 0, 0);
      }
    }
  }

  legendBox() {
    if (!this.legendElement) {
      return null;
    }
    const rect = this.legendElement.getBoundingClientRect();
    return [rect.width, rect.height];
  }

  reportLegend() {
    const box = this.legendBox();
    if (!box) {
      return;
    }
    const last = this.legendSize;
    if (!last || Math.abs(box[0] - last[0]) > 1 || Math.abs(box[1] - last[1]) > 1) {
      this.legendSize = box;
      this.invoke("LegendSize", box[0], box[1]);
    }
  }

  queuePointer(clientX, clientY, target, click) {
    this.pendingPointer = { clientX, clientY, target, click };
    if (!this.frame) {
      this.frame = requestAnimationFrame(() => {
        this.frame = 0;
        const p = this.pendingPointer;
        if (p) {
          this.handlePointer(p.clientX, p.clientY, p.target, p.click);
        }
      });
    }
  }

  handlePointer(clientX, clientY, target, click) {
    const hit = this.hit;
    if (!hit) {
      return;
    }
    if (click !== (hit.trigger === "click")) {
      return;
    }
    if (hit.eventType === "item") {
      const element = target?.closest?.("[data-recharts-item-index]");
      if (element && this.wrapper.contains(element)) {
        const id = element.getAttribute("data-recharts-item-id");
        const index = Number(element.getAttribute("data-recharts-item-index"));
        if (click || !this.item || this.item.id !== id || this.item.index !== index) {
          this.item = { id, index };
          this.invoke("ItemPointer", click, id, index);
        }
      } else if (this.item && !click) {
        this.item = null;
        this.invoke("ItemPointer", false, null, 0);
      }
      return;
    }
    const pointer = relativeCoordinate(this.wrapper, clientX, clientY);
    const props = activeProps(hit, pointer);
    if (props && props.index != null && props.index >= 0) {
      this.live = props.coordinate;
      if (click || this.axisIndex !== props.index) {
        this.axisIndex = props.index;
        this.invoke("AxisPointer", click, props.index, props.coordinate.x, props.coordinate.y);
      }
      this.placeTooltip();
    } else if (!click) {
      this.leaveAxis();
    }
  }

  leaveAxis() {
    this.live = null;
    if (this.axisIndex !== null) {
      this.axisIndex = null;
      this.invoke("AxisPointer", false, null, 0, 0);
    }
  }

  leave() {
    if (this.frame) {
      cancelAnimationFrame(this.frame);
      this.frame = 0;
    }
    this.pendingPointer = null;
    const hit = this.hit;
    if (hit && hit.trigger === "click") {
      return;
    }
    this.leaveAxis();
    if (this.item) {
      this.item = null;
      this.invoke("ItemPointer", false, null, 0);
    }
  }

  currentCoordinate() {
    const el = this.tooltipElement;
    if (!el) {
      return null;
    }
    if (el.getAttribute("data-pointer") === "true" && this.live) {
      return this.live;
    }
    const x = el.getAttribute("data-x");
    const y = el.getAttribute("data-y");
    if (x == null || y == null || x === "" || y === "") {
      return null;
    }
    return { x: Number(x), y: Number(y) };
  }

  placeTooltip() {
    const el = this.tooltipElement;
    const settings = this.tooltip;
    if (!el || !settings) {
      return;
    }
    const coordinate = this.currentCoordinate();
    if (this.dismissedAt) {
      if (!coordinate || coordinate.x !== this.dismissedAt.x || coordinate.y !== this.dismissedAt.y) {
        this.dismissedAt = null;
        el.style.visibility = el.getAttribute("data-visible") === "true" ? "visible" : "hidden";
      } else {
        el.style.visibility = "hidden";
        return;
      }
    }
    // With nothing to point at there's nothing to place: return before measuring, which would make the browser lay the
    // page out again on every resize and redraw.
    if (!coordinate) {
      return;
    }
    const rect = el.getBoundingClientRect();
    const active = el.getAttribute("data-active") === "true";
    if (!(rect.width > 0 && rect.height > 0)) {
      return;
    }
    const [vx, vy, vw, vh] = settings.viewBox;
    const translateX = translateXY(settings, coordinate, "x", settings.offset, rect.width, vx, vw);
    const translateY = translateXY(settings, coordinate, "y", settings.offset, rect.height, vy, vh);
    const transform = settings.useTranslate3d
      ? `translate3d(${translateX}px, ${translateY}px, 0)`
      : `translate(${translateX}px, ${translateY}px)`;
    const transition = settings.animate && active ? `transform ${settings.duration}ms ${settings.easing}` : "";
    // Compare with what was last applied, not with the style: browsers normalize it (400ms reads back as 0.4s), and
    // writing a style that never compares equal would wake the mutation observer forever.
    if (this.applied?.element !== el || this.applied.transition !== transition || el.style.transition === "") {
      if (transition || el.style.transition) {
        el.style.transition = transition;
      }
    }
    if (this.applied?.element !== el || this.applied.transform !== transform || el.style.transform === "") {
      el.style.transform = transform;
    }
    this.applied = { element: el, transition, transform };
    const classes = [
      translateX >= coordinate.x ? TOOLTIP_CLASSES[0] : TOOLTIP_CLASSES[1],
      translateY >= coordinate.y ? TOOLTIP_CLASSES[2] : TOOLTIP_CLASSES[3],
    ];
    for (const c of TOOLTIP_CLASSES) {
      const wanted = classes.includes(c);
      if (el.classList.contains(c) !== wanted) {
        el.classList.toggle(c, wanted);
      }
    }
  }

  axisFont(key) {
    // Before the axis is drawn its labels' font is the chart's own, which they inherit.
    const element = this.wrapper.querySelector(`[data-recharts-axis="${key}"] .recharts-cartesian-axis-tick-value`) ?? this.wrapper;
    const style = window.getComputedStyle(element);
    return `${style.fontSize}|${style.letterSpacing}`;
  }

  // noinspection JSUnusedGlobalSymbols
  sync(payload) {
    this.hit = payload.hit ?? null;
    this.tooltip = payload.tooltip ?? null;
    this.attach();
    this.animator.scan();

    const fonts = {};
    for (const key of payload.fontKeys ?? []) {
      const font = this.axisFont(key);
      if (font != null) {
        fonts[key] = font;
      }
    }
    const sizes = (payload.measure ?? []).map(({ text, fontKey }) => {
      let style = {};
      const font = fontKey ? fonts[fontKey] : null;
      if (font) {
        const [fontSize, letterSpacing] = font.split("|");
        style = { fontSize, letterSpacing: letterSpacing === "normal" ? "" : letterSpacing };
      }
      return measureText(text, style);
    });

    const yAxisWidths = {};
    for (const key of payload.autoYAxes ?? []) {
      const ticks = this.wrapper.querySelectorAll(`[data-recharts-axis="${key}"] .recharts-cartesian-axis-tick-value`);
      let max = 0;
      ticks.forEach((t) => {
        const width = t.getBoundingClientRect().width;
        if (width > max) {
          max = width;
        }
      });
      if (ticks.length) {
        const label = this.wrapper.querySelector(`[data-recharts-axis-label="${key}"]`);
        yAxisWidths[key] = [max, label ? label.getBoundingClientRect().width : 0];
      }
    }

    const legend = this.legendBox();
    if (legend) {
      this.legendSize = legend;
    }
    this.placeTooltip();
    return { sizes, fonts, yAxisWidths, legend };
  }

  // noinspection JSUnusedGlobalSymbols
  dispose() {
    this.disposed = true;
    if (this.frame) {
      cancelAnimationFrame(this.frame);
    }
    this.wrapper.removeEventListener("mousemove", this.onMouseMove);
    this.wrapper.removeEventListener("mouseleave", this.onMouseLeave);
    this.wrapper.removeEventListener("click", this.onClick);
    this.wrapper.removeEventListener("touchmove", this.onTouchMove);
    this.wrapper.removeEventListener("touchend", this.onMouseLeave);
    this.wrapper.removeEventListener("keydown", this.onKeyDown);
    this.wrapper.removeEventListener("focusin", this.onFocusIn);
    this.wrapper.removeEventListener("focusout", this.onFocusOut);
    document.removeEventListener("keydown", this.onEscape);
    this.resizeObserver.disconnect();
    this.mutationObserver.disconnect();
    this.animator.dispose();
  }
}

// noinspection JSUnusedGlobalSymbols
export function createChart(wrapper, dotnet) {
  return new ChartController(wrapper, dotnet);
}

class ResizeController {
  constructor(element, dotnet, debounce) {
    this.timer = 0;
    this.wait = 0;
    this.last = null;
    this.busy = false;
    this.pending = null;
    this.ready = 0;
    this.disposed = false;
    const send = (width, height) => {
      const w = Math.round(width);
      const h = Math.round(height);
      if (this.last && this.last[0] === w && this.last[1] === h) {
        return;
      }
      this.last = [w, h];
      this.busy = true;
      const start = performance.now();
      dotnet.invokeMethodAsync("Resize", width, height).catch(() => {}).finally(() => {
        this.busy = false;
        // A redraw that fits in a frame follows every resize, as recharts redraws. A slower one (a big chart, or an app
        // on the WebAssembly interpreter) would take every frame of a resize, leaving none to paint or follow the
        // pointer in. So after a slow redraw the next waits twice as long as this one took, then draws the latest size.
        const took = performance.now() - start;
        this.ready = took > 16 ? performance.now() + 2 * took : 0;
        flush();
      });
    };
    const flush = () => {
      if (this.disposed || this.busy || this.wait || !this.pending) {
        return;
      }
      const delay = this.ready - performance.now();
      if (delay > 0) {
        this.wait = setTimeout(() => {
          this.wait = 0;
          flush();
        }, delay);
        return;
      }
      const [width, height] = this.pending;
      this.pending = null;
      send(width, height);
    };
    const report = (width, height) => {
      this.pending = [width, height];
      flush();
    };
    this.observer = new ResizeObserver((entries) => {
      const entry = entries[0];
      if (!entry) {
        return;
      }
      const { width, height } = entry.contentRect;
      if (debounce > 0) {
        if (!this.timer) {
          this.timer = setTimeout(() => {
            this.timer = 0;
            const rect = element.getBoundingClientRect();
            report(rect.width, rect.height);
          }, debounce);
        }
      } else {
        report(width, height);
      }
    });
    const rect = element.getBoundingClientRect();
    report(rect.width, rect.height);
    this.observer.observe(element);
  }

  // noinspection JSUnusedGlobalSymbols
  dispose() {
    this.disposed = true;
    clearTimeout(this.timer);
    clearTimeout(this.wait);
    this.observer.disconnect();
  }
}

// noinspection JSUnusedGlobalSymbols
export function observeSize(element, dotnet, debounce) {
  return new ResizeController(element, dotnet, debounce);
}
