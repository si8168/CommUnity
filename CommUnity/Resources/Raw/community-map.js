"use strict";

(() => {
  const container = document.getElementById("map");
  const message = document.getElementById("map-message");
  const centre = [174.7633, -36.8485];
  const mapLibreBase = "https://unpkg.com/maplibre-gl@6.17.0/dist/";
  const leafletBase = "https://unpkg.com/leaflet@1.9.4/dist/";
  const styleUrl = "https://tiles.openfreemap.org/styles/positron";
  const reportKind = "Report";
  const emptyPoints = { type: "FeatureCollection", features: [] };

  let palette = {
    dark: false, background: "#f8f9f6", surface: "#e3eef6", text: "#243247",
    muted: "#435065", border: "#8fb2cd", accent: "#326fa8", link: "#1f5a91",
    report: "#d64c3e", care: "#3875d7", location: "#21845d"
  };
  let pins = [];
  let location = null;
  let renderer;
  let starting = false;

  function showMessage(text) {
    message.textContent = text;
    message.hidden = !text;
  }

  function withTimeout(promise, milliseconds) {
    let timer;
    const timeout = new Promise((_, reject) => {
      timer = setTimeout(() => reject(new Error("Map request timed out.")), milliseconds);
    });
    return Promise.race([promise, timeout]).finally(() => clearTimeout(timer));
  }

  function loadAsset(tag, property, url, attributes = {}) {
    return new Promise((resolve, reject) => {
      const element = Object.assign(document.createElement(tag), attributes);
      element.onload = resolve;
      element.onerror = () => {
        element.remove();
        reject(new Error("Could not load " + url));
      };
      element[property] = url;
      document.head.appendChild(element);
    });
  }

  function applyTheme() {
    const root = document.documentElement;
    root.classList.toggle("dark-map", palette.dark);
    for (const key of ["background", "surface", "text", "muted", "border", "link"]) {
      root.style.setProperty("--map-" + key, palette[key]);
    }
    renderer?.applyTheme();
  }

  window.setCommunityTheme = theme => {
    palette = theme;
    applyTheme();
  };

  window.renderCommunityPins = (items, showReports, showCare) => {
    const visiblePins = items.filter(pin =>
      Number.isFinite(pin.latitude) && Number.isFinite(pin.longitude) &&
      (pin.kind === reportKind ? showReports : showCare));
    // Returning from Settings can refresh the same data. Keep the view and open popup.
    if (JSON.stringify(visiblePins) === JSON.stringify(pins)) return;
    pins = visiblePins;
    renderer?.drawPins(true);
  };

  window.showCommunityLocation = (latitude, longitude) => {
    if (!Number.isFinite(latitude) || !Number.isFinite(longitude)) return;
    location = [longitude, latitude];
    renderer?.showLocation();
  };

  function makeText(tag, className, text) {
    const element = document.createElement(tag);
    element.className = className;
    element.textContent = text;
    return element;
  }

  function makePopup(pin) {
    const popup = document.createElement("div");
    popup.className = "pin-popup";
    popup.appendChild(makeText("div", "pin-title", pin.title));
    if (pin.kind === reportKind && pin.authorDisplayName) {
      popup.appendChild(makeText("div", "pin-author", "By " + pin.authorDisplayName));
    }
    popup.appendChild(makeText("div", "pin-type", pin.kind + " · " + (pin.category || "General")));
    if (pin.description) popup.appendChild(makeText("div", "pin-description", pin.description));
    popup.appendChild(makeText("div", "pin-status", "Status: " + (pin.status || "Unknown")));
    if (pin.kind === reportKind && Number.isInteger(pin.id) && pin.id > 0) {
      const link = makeText("a", "pin-link", "View report and vote");
      link.href = "community://report/" + encodeURIComponent(pin.id);
      popup.appendChild(link);
    }
    return popup;
  }

  function point(coordinates, properties = {}) {
    return { type: "Feature", geometry: { type: "Point", coordinates }, properties };
  }

  function pointCollection(features) {
    return { type: "FeatureCollection", features };
  }

  function mix(first, second, amount) {
    const channels = [1, 3, 5].map(index => {
      const start = parseInt(first.slice(index, index + 2), 16);
      const end = parseInt(second.slice(index, index + 2), 16);
      return Math.round(start + (end - start) * amount);
    });
    return "rgb(" + channels.join(",") + ")";
  }

  function colorBasemap(map, layers) {
    const { background, text, accent, dark } = palette;
    const water = mix(background, accent, dark ? 0.30 : 0.22);
    const park = mix(background, "#42986f", dark ? 0.27 : 0.20);
    const localRoad = mix(background, text, dark ? 0.30 : 0.14);
    const majorRoad = mix(background, accent, dark ? 0.54 : 0.32);
    for (const layer of layers) {
      const { id, type, "source-layer": source } = layer;
      if (type === "background") {
        map.setPaintProperty(id, "background-color", background);
      } else if (type === "fill") {
        const color = source === "water" ? water
          : source === "park" || source === "landcover" ? park
          : mix(background, text, source === "building" ? 0.22 : 0.08);
        map.setPaintProperty(id, "fill-color", color);
        if (layer.paint?.["fill-outline-color"]) {
          map.setPaintProperty(id, "fill-outline-color", color);
        }
      } else if (type === "line") {
        const color = source === "waterway" ? water
          : id.includes("casing") ? mix(background, text, dark ? 0.12 : 0.09)
          : /motorway|highway_major/.test(id) ? majorRoad : localRoad;
        map.setPaintProperty(id, "line-color", color);
      } else if (type === "symbol" && layer.layout?.["text-field"]) {
        map.setPaintProperty(id, "text-color", text);
        map.setPaintProperty(id, "text-halo-color", background);
        map.setPaintProperty(id, "text-halo-width", 1.3);
      }
    }
  }

  async function createVectorMap() {
    const [gl] = await withTimeout(Promise.all([
      import(mapLibreBase + "maplibre-gl.mjs"),
      loadAsset("link", "href", mapLibreBase + "maplibre-gl.css", { rel: "stylesheet" })
    ]), 10000);

    const map = new gl.Map({
      container, style: styleUrl, center: centre, zoom: 11,
      dragRotate: false, pitchWithRotate: false, touchPitch: false
    });
    try {
      await withTimeout(new Promise(resolve => map.once("load", resolve)), 12000);
      const basemapLayers = map.getStyle().layers;
      map.addControl(new gl.NavigationControl({ showCompass: false }), "top-right");
      map.touchZoomRotate.disableRotation();
      map.addSource("community-pins", { type: "geojson", data: emptyPoints });
      map.addSource("community-location", { type: "geojson", data: emptyPoints });
      const circlePaint = {
        "circle-radius": 8, "circle-color": palette.report,
        "circle-stroke-color": "#ffffff", "circle-stroke-width": 2
      };
      map.addLayer({ id: "community-pins", type: "circle", source: "community-pins", paint: circlePaint });
      map.addLayer({
        id: "community-location", type: "circle", source: "community-location",
        paint: { ...circlePaint, "circle-radius": 9, "circle-color": palette.location }
      });

      let popup;
      function openPopup(coordinates, content) {
        popup?.remove();
        popup = new gl.Popup({ offset: 11 }).setLngLat(coordinates).setDOMContent(content).addTo(map);
      }
      map.on("click", "community-pins", event => {
        const feature = event.features[0];
        const coordinates = feature.geometry.coordinates.slice();
        while (Math.abs(event.lngLat.lng - coordinates[0]) > 180) {
          coordinates[0] += event.lngLat.lng > coordinates[0] ? 360 : -360;
        }
        openPopup(coordinates, makePopup(feature.properties));
      });
      map.on("click", "community-location", () => {
        openPopup(location, makeText("div", "pin-title", "Your approximate location"));
      });
      for (const id of ["community-pins", "community-location"]) {
        map.on("mouseenter", id, () => { map.getCanvas().style.cursor = "pointer"; });
        map.on("mouseleave", id, () => { map.getCanvas().style.cursor = ""; });
      }
      return {
        applyTheme() {
          colorBasemap(map, basemapLayers);
          map.setPaintProperty("community-pins", "circle-color",
            ["match", ["get", "kind"], reportKind, palette.report, palette.care]);
          map.setPaintProperty("community-location", "circle-color", palette.location);
        },
        drawPins(fit) {
          popup?.remove();
          const features = pins.map(pin => point([pin.longitude, pin.latitude], {
            id: pin.id, kind: pin.kind, title: pin.title, description: pin.description,
            category: pin.category, status: pin.status, authorDisplayName: pin.authorDisplayName || ""
          }));
          map.getSource("community-pins").setData(pointCollection(features));
          if (fit && features.length) {
            const bounds = new gl.LngLatBounds();
            features.forEach(feature => bounds.extend(feature.geometry.coordinates));
            map.fitBounds(bounds, { padding: 30, maxZoom: 14, duration: 0 });
          }
        },
        showLocation() {
          map.getSource("community-location").setData(pointCollection([point(location)]));
          map.jumpTo({ center: location, zoom: 14 });
        },
        resize() { map.resize(); }
      };
    } catch (error) {
      map.remove();
      throw error;
    }
  }

  async function createRasterMap() {
    await withTimeout(Promise.all([
      window.L ? Promise.resolve() : loadAsset("script", "src", leafletBase + "leaflet.js"),
      loadAsset("link", "href", leafletBase + "leaflet.css", { rel: "stylesheet" })
    ]), 10000);

    const L = window.L;
    const toLatLng = coordinates => [coordinates[1], coordinates[0]];
    const map = L.map(container).setView(toLatLng(centre), 11);
    const tiles = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
      maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    });
    tiles.on("tileerror", () => showMessage("Some map tiles are unavailable."));
    tiles.on("tileload", () => showMessage(""));
    tiles.addTo(map);
    const pinsLayer = L.layerGroup().addTo(map);
    let locationMarker;
    return {
      applyTheme() {
        pinsLayer.eachLayer(marker => marker.setStyle({ fillColor: marker.options.pinKind === reportKind
          ? palette.report : palette.care }));
        locationMarker?.setStyle({ fillColor: palette.location });
      },
      drawPins(fit) {
        pinsLayer.clearLayers();
        const bounds = [];
        for (const pin of pins) {
          const coordinates = [pin.latitude, pin.longitude];
          bounds.push(coordinates);
          L.circleMarker(coordinates, {
            radius: 8, color: "#ffffff", weight: 2, fillOpacity: 1, pinKind: pin.kind,
            fillColor: pin.kind === reportKind ? palette.report : palette.care
          }).addTo(pinsLayer).bindPopup(makePopup(pin));
        }
        if (fit && bounds.length) map.fitBounds(bounds, { padding: [30, 30], maxZoom: 14 });
      },
      showLocation() {
        const coordinates = toLatLng(location);
        if (locationMarker) {
          locationMarker.setLatLng(coordinates);
        } else {
          locationMarker = L.circleMarker(coordinates, {
            radius: 9, color: "#ffffff", weight: 2, fillColor: palette.location, fillOpacity: 1
          }).addTo(map).bindPopup("Your approximate location");
        }
        map.setView(coordinates, 14);
      },
      resize() { map.invalidateSize({ pan: false }); }
    };
  }

  async function startMap() {
    if (starting || renderer) return;
    starting = true;
    showMessage("Loading map…");
    try {
      try {
        renderer = await createVectorMap();
      } catch (error) {
        console.warn("Vector map unavailable. Loading the raster map.", error);
        renderer = await createRasterMap();
      }
      applyTheme();
      renderer.drawPins(true);
      if (location) renderer.showLocation();
      renderer.resize();
      showMessage("");
    } catch (error) {
      console.error("Map unavailable.", error);
      showMessage("Map unavailable. Try Refresh or browse reports.");
    } finally {
      starting = false;
    }
  }

  window.retryCommunityMap = () => { void startMap(); };
  if (typeof ResizeObserver !== "undefined") {
    new ResizeObserver(() => renderer?.resize()).observe(container);
  }
  void startMap();
})();
