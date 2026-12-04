// Run the real WebView scripts against an in-memory MapLibre/DOM stand-in.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const raw = path.join(process.argv[2], "Resources", "Raw");
const maps = [];

class Element {
  constructor(tag = "div") {
    this.tagName = tag;
    this.children = [];
    this.hidden = false;
    this.textContent = "";
    this.style = { setProperty() {} };
    this.classList = { toggle() {} };
  }
  appendChild(child) { this.children.push(child); child.onload?.(); return child; }
  remove() {}
}
class Map {
  constructor(options) {
    this.options = options;
    this.sources = {};
    this.handlers = {};
    this.touchZoomRotate = { disableRotation() {} };
    maps.push(this);
  }
  once(_event, callback) { callback(); }
  getStyle() { return { layers: [] }; }
  addControl() {}
  addSource(id, source) { this.sources[id] = { data: source.data, setData(data) { this.data = data; } }; }
  addLayer() {}
  getSource(id) { return this.sources[id]; }
  on(event, layerOrCallback, callback) { this.handlers[event + (callback ? `:${layerOrCallback}` : "")] = callback || layerOrCallback; }
  setPaintProperty() {}
  setMinZoom() {}
  setMaxBounds(bounds) { this.bounds = bounds; }
  fitBounds() {}
  getZoom() { return 13; }
  areTilesLoaded() { return true; }
  resize() {}
  jumpTo() {}
  getCanvas() { return { style: {} }; }
  remove() {}
}
class LngLatBounds {
  constructor() { this.coordinates = []; }
  extend(coordinate) { this.coordinates.push(coordinate); }
}
class Popup {
  setLngLat(coordinates) { this.coordinates = coordinates; return this; }
  setDOMContent(content) { this.content = content; return this; }
  addTo() { globalThis.lastPopup = this; return this; }
  remove() {}
}

globalThis.testMapLibre = { Map, LngLatBounds, Popup, NavigationControl: class {} };
const moduleUrl = "data:text/javascript," + encodeURIComponent(
  "export const Map = globalThis.testMapLibre.Map;" +
  "export const LngLatBounds = globalThis.testMapLibre.LngLatBounds;" +
  "export const Popup = globalThis.testMapLibre.Popup;" +
  "export const NavigationControl = globalThis.testMapLibre.NavigationControl;"
);

function load(scriptName) {
  const elements = new MapObject();
  const window = { location: { href: "" }, maplibregl: globalThis.testMapLibre };
  const document = {
    head: new Element("head"), documentElement: new Element("html"),
    getElementById(id) {
      if (!elements[id]) elements[id] = new Element(id);
      return elements[id];
    },
    createElement(tag) { return new Element(tag); }
  };
  const source = fs.readFileSync(path.join(raw, scriptName), "utf8");
  const script = new vm.Script(source, {
    filename: scriptName,
    importModuleDynamically: () => import(moduleUrl)
  });
  script.runInNewContext({ window, document, console, setTimeout, clearTimeout });
  return { window, document };
}

function MapObject() { return Object.create(null); }
const tick = () => new Promise(resolve => setTimeout(resolve, 10));

async function picker() {
  maps.length = 0;
  const { window, document } = load("location-picker.js");
  window.setLocationPickerOrigin(-36.8485, 174.7633);
  await tick();
  assert.equal(maps.length, 1, "origin creates one MapLibre map");
  const map = maps[0];
  const area = map.getSource("picker-area").data.features[0].geometry.coordinates[0];
  assert.equal(area.length, 65, "selectable 1 km circle is closed");
  assert.deepEqual(Array.from(map.getSource("picker-origin").data.features[0].geometry.coordinates),
    [174.7633, -36.8485]);
  map.handlers.click({ lngLat: { lng: 174.765, lat: -36.8485 } });
  assert.match(window.location.href, /^communitylocation:\/\/selected\?latitude=-36\.8485000&longitude=174\.7650000$/);
  window.location.href = "";
  map.handlers.click({ lngLat: { lng: 174.79, lat: -36.8485 } });
  assert.equal(window.location.href, "", "distant points cannot be selected");
  assert.match(document.getElementById("message").textContent, /1 km/);
  window.setLocationPickerSelection(-36.8485, 174.765);
  assert.equal(map.getSource("picker-selected").data.features.length, 1);
  window.setLocationPickerSelection(-36.8485, 174.79);
  assert.equal(map.getSource("picker-selected").data.features.length, 1,
    "an invalid selection does not replace the previous marker");
  window.clearLocationPickerOrigin();
  assert.equal(map.getSource("picker-area").data.features.length, 0);
  assert.equal(map.bounds, null);
}

async function community() {
  maps.length = 0;
  const { window } = load("community-map.js");
  await tick();
  assert.equal(maps.length, 1);
  const map = maps[0];
  const pins = [
    { id: 8, kind: "Report", title: "<script>unsafe</script>", latitude: -36.84,
      longitude: 174.76, category: "Road", status: "Active" },
    { id: 9, kind: "CareRequest", title: "Help", latitude: -36.85,
      longitude: 174.77, category: "General", status: "Open" },
    { id: 10, kind: "Report", title: "Invalid", latitude: NaN,
      longitude: 174.76 }
  ];
  window.renderCommunityPins(pins, true, false);
  let features = map.getSource("community-pins").data.features;
  assert.deepEqual(Array.from(features, feature => feature.properties.id), [8]);
  map.handlers["click:community-pins"]({
    features: [{ geometry: { coordinates: [174.76, -36.84] }, properties: features[0].properties }],
    lngLat: { lng: 174.76 }
  });
  const popup = globalThis.lastPopup.content;
  assert.equal(popup.children[0].textContent, "<script>unsafe</script>");
  assert.equal(popup.children[0].children.length, 0, "report titles are inserted as text");
  assert.equal(popup.children.at(-1).href, "community://report/8");
  window.renderCommunityPins(pins, false, true);
  features = map.getSource("community-pins").data.features;
  assert.deepEqual(Array.from(features, feature => feature.properties.id), [9]);
  window.showCommunityLocation(-36.8485, 174.7633);
  assert.equal(map.getSource("community-location").data.features.length, 1);
  window.showCommunityLocation(NaN, 174.7633);
  assert.equal(map.getSource("community-location").data.features.length, 1);
}

async function preview() {
  maps.length = 0;
  const { window } = load("report-map-snapshot.js");
  window.renderReportMapPreview(-36.850381, 174.767211, 7);
  assert.equal(maps.length, 1);
  maps[0].getCanvas = () => { throw new Error("Preview must not export the WebGL canvas"); };
  await tick();
  assert.equal(maps[0].options.interactive, false);
  assert.equal(window.location.href, "communitymap://ready/7");
}

(async () => { await picker(); await community(); await preview(); })().then(() => {
  console.log("MapLibre picker, community map, and report preview behavior passed");
}).catch(error => { console.error(error); process.exitCode = 1; });
