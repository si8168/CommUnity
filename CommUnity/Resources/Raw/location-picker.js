"use strict";

(() => {
  const container = document.getElementById("map");
  const message = document.getElementById("message");
  const mapLibreBase = "https://unpkg.com/maplibre-gl@6.17.0/dist/";
  const leafletBase = "https://unpkg.com/leaflet@1.9.4/dist/";
  const styleUrl = "https://tiles.openfreemap.org/styles/positron";
  const emptyFeatures = { type: "FeatureCollection", features: [] };
  const earthRadiusMetres = 6371008.8;
  const selectionRadiusMetres = 1000;

  let renderer;
  let starting = false;
  let origin;
  let selected;
  let palette = {
    dark: false, background: "#f8f9f6", surface: "#e3eef6",
    text: "#243247", accent: "#326fa8", location: "#21845d"
  };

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
      if (type === "background") map.setPaintProperty(id, "background-color", background);
      else if (type === "fill") {
        const color = source === "water" ? water
          : source === "park" || source === "landcover" ? park
          : mix(background, text, source === "building" ? 0.22 : 0.08);
        map.setPaintProperty(id, "fill-color", color);
        if (layer.paint?.["fill-outline-color"])
          map.setPaintProperty(id, "fill-outline-color", color);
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

  function applyTheme() {
    const root = document.documentElement;
    root.classList.toggle("dark-map", palette.dark);
    root.style.setProperty("--map-background", palette.background);
    root.style.setProperty("--map-surface", palette.surface);
    root.style.setProperty("--map-text", palette.text);
    root.style.setProperty("--map-accent", palette.accent);
    renderer?.applyTheme();
  }

  window.setLocationPickerTheme = theme => {
    palette = theme;
    applyTheme();
  };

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

  function point(coordinates) {
    return { type: "Feature", geometry: { type: "Point", coordinates }, properties: {} };
  }

  function pointData(coordinates) {
    return { type: "FeatureCollection", features: coordinates ? [point(coordinates)] : [] };
  }

  // A geodesic circle keeps the selectable area at 1 km at every zoom level.
  function circleCoordinates(center) {
    const latitude = center[1] * Math.PI / 180;
    const longitude = center[0] * Math.PI / 180;
    const angularDistance = selectionRadiusMetres / earthRadiusMetres;
    const coordinates = [];
    for (let index = 0; index < 64; index++) {
      const bearing = index * 2 * Math.PI / 64;
      const lat = Math.asin(Math.sin(latitude) * Math.cos(angularDistance) +
        Math.cos(latitude) * Math.sin(angularDistance) * Math.cos(bearing));
      const lon = longitude + Math.atan2(
        Math.sin(bearing) * Math.sin(angularDistance) * Math.cos(latitude),
        Math.cos(angularDistance) - Math.sin(latitude) * Math.sin(lat));
      coordinates.push([lon * 180 / Math.PI, lat * 180 / Math.PI]);
    }
    coordinates.push(coordinates[0]);
    return coordinates;
  }

  function circleData(coordinates) {
    return { type: "FeatureCollection", features: coordinates ? [{
      type: "Feature", properties: {},
      geometry: { type: "Polygon", coordinates: [coordinates] }
    }] : [] };
  }

  function distanceMetres(first, second) {
    const lat1 = first[1] * Math.PI / 180;
    const lat2 = second[1] * Math.PI / 180;
    const latDelta = lat2 - lat1;
    const lonDelta = (second[0] - first[0]) * Math.PI / 180;
    const a = Math.sin(latDelta / 2) ** 2 + Math.cos(lat1) * Math.cos(lat2) *
      Math.sin(lonDelta / 2) ** 2;
    return 2 * earthRadiusMetres * Math.asin(Math.min(1, Math.sqrt(a)));
  }

  function selectOnMap(coordinates) {
    if (!origin) return;
    if (distanceMetres(origin, coordinates) > selectionRadiusMetres) {
      showMessage("Choose a point inside the 1 km circle.");
      setTimeout(() => showMessage(""), 1800);
      return;
    }
    window.location.href = "communitylocation://selected?latitude=" +
      coordinates[1].toFixed(7) + "&longitude=" + coordinates[0].toFixed(7);
  }

  async function createVectorMap() {
    const [gl] = await withTimeout(Promise.all([
      import(mapLibreBase + "maplibre-gl.mjs"),
      loadAsset("link", "href", mapLibreBase + "maplibre-gl.css", { rel: "stylesheet" })
    ]), 10000);

    const map = new gl.Map({
      container, style: styleUrl, center: origin || [174.7633, -36.8485], zoom: 14,
      dragRotate: false, pitchWithRotate: false, touchPitch: false
    });
    try {
      await withTimeout(new Promise(resolve => map.once("load", resolve)), 12000);
      const basemapLayers = map.getStyle().layers;
      map.addControl(new gl.NavigationControl({ showCompass: false }), "top-right");
      map.touchZoomRotate.disableRotation();
      map.addSource("picker-area", { type: "geojson", data: emptyFeatures });
      map.addSource("picker-origin", { type: "geojson", data: emptyFeatures });
      map.addSource("picker-selected", { type: "geojson", data: emptyFeatures });
      map.addLayer({ id: "picker-area", type: "fill", source: "picker-area",
        paint: { "fill-color": "#326fa8", "fill-opacity": 0.10 } });
      map.addLayer({ id: "picker-area-outline", type: "line", source: "picker-area",
        paint: { "line-color": "#326fa8", "line-width": 2 } });
      map.addLayer({ id: "picker-origin", type: "circle", source: "picker-origin",
        paint: { "circle-radius": 4, "circle-color": "#21845d" } });
      map.addLayer({ id: "picker-selected", type: "circle", source: "picker-selected",
        paint: { "circle-radius": 8, "circle-color": "#326fa8",
          "circle-stroke-color": "#ffffff", "circle-stroke-width": 3 } });
      map.on("click", event => selectOnMap([event.lngLat.lng, event.lngLat.lat]));

      return {
        applyTheme() {
          colorBasemap(map, basemapLayers);
          map.setPaintProperty("picker-area", "fill-color", palette.accent);
          map.setPaintProperty("picker-area-outline", "line-color", palette.accent);
          map.setPaintProperty("picker-selected", "circle-color", palette.accent);
          map.setPaintProperty("picker-origin", "circle-color", palette.location);
        },
        setOrigin(coordinates) {
          map.setMinZoom(0);
          const perimeter = circleCoordinates(coordinates);
          map.getSource("picker-area").setData(circleData(perimeter));
          map.getSource("picker-origin").setData(pointData(coordinates));
          const bounds = new gl.LngLatBounds();
          perimeter.forEach(coordinate => bounds.extend(coordinate));
          map.fitBounds(bounds, { padding: 14, duration: 0 });
          map.setMinZoom(map.getZoom());
          map.setMaxBounds(bounds);
          map.resize();
        },
        setSelection(coordinates) {
          map.getSource("picker-selected").setData(pointData(coordinates));
        },
        clearOrigin() {
          map.getSource("picker-area").setData(emptyFeatures);
          map.getSource("picker-origin").setData(emptyFeatures);
          map.getSource("picker-selected").setData(emptyFeatures);
          map.setMinZoom(0);
          map.setMaxBounds(null);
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
    const initial = origin || [174.7633, -36.8485];
    const map = L.map(container, { scrollWheelZoom: false })
      .setView([initial[1], initial[0]], 14);
    const tiles = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
      maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    });
    tiles.on("tileerror", () => showMessage("Some map tiles are unavailable."));
    tiles.on("tileload", () => showMessage(""));
    tiles.addTo(map);
    map.on("click", event => selectOnMap([event.latlng.lng, event.latlng.lat]));
    let circle;
    let startMarker;
    let selectedMarker;

    return {
      applyTheme() {
        circle?.setStyle({ color: palette.accent, fillColor: palette.accent });
        startMarker?.setStyle({ color: palette.location, fillColor: palette.location });
        selectedMarker?.setStyle({ fillColor: palette.accent });
      },
      setOrigin(coordinates) {
        circle?.remove();
        startMarker?.remove();
        const latLng = [coordinates[1], coordinates[0]];
        circle = L.circle(latLng, { radius: selectionRadiusMetres,
          color: palette.accent, weight: 2, fillColor: palette.accent,
          fillOpacity: 0.10, interactive: false }).addTo(map);
        startMarker = L.circleMarker(latLng, { radius: 4, color: palette.location,
          weight: 2, fillColor: palette.location, fillOpacity: 1, interactive: false }).addTo(map);
        const bounds = circle.getBounds();
        map.setMinZoom(0);
        map.fitBounds(bounds, { padding: [8, 8], animate: false });
        map.setMinZoom(map.getZoom());
        map.setMaxBounds(bounds);
        map.options.maxBoundsViscosity = 1;
        map.invalidateSize();
      },
      setSelection(coordinates) {
        selectedMarker?.remove();
        selectedMarker = coordinates ? L.circleMarker([coordinates[1], coordinates[0]], {
          radius: 8, color: "#ffffff", weight: 3,
          fillColor: palette.accent, fillOpacity: 1, interactive: false
        }).addTo(map) : null;
      },
      clearOrigin() {
        circle?.remove();
        startMarker?.remove();
        selectedMarker?.remove();
        circle = startMarker = selectedMarker = null;
        map.setMinZoom(0);
        map.setMaxBounds(null);
      },
      resize() { map.invalidateSize({ pan: false }); }
    };
  }

  async function startMap() {
    if (starting || renderer || !origin) return;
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
      if (origin) {
        renderer.setOrigin(origin);
        renderer.setSelection(selected);
        renderer.resize();
        showMessage("");
      }
    } catch (error) {
      console.error("Map unavailable.", error);
      showMessage("Map unavailable. Your current location can still be used.");
    } finally {
      starting = false;
    }
  }

  window.setLocationPickerOrigin = (latitude, longitude) => {
    if (!Number.isFinite(latitude) || !Number.isFinite(longitude)) return;
    origin = [longitude, latitude];
    selected = null;
    if (renderer) {
      renderer.setOrigin(origin);
      renderer.setSelection(selected);
      showMessage("");
    } else {
      void startMap();
    }
  };

  window.setLocationPickerSelection = (latitude, longitude) => {
    const coordinates = [longitude, latitude];
    if (!origin || !coordinates.every(Number.isFinite) ||
        distanceMetres(origin, coordinates) > selectionRadiusMetres) return;
    selected = coordinates;
    renderer?.setSelection(selected);
  };

  window.clearLocationPickerSelection = () => {
    selected = null;
    renderer?.setSelection(null);
  };

  window.clearLocationPickerOrigin = () => {
    origin = null;
    selected = null;
    renderer?.clearOrigin();
    showMessage("Finding your location…");
  };

  window.setLocationPickerMessage = showMessage;
  if (typeof ResizeObserver !== "undefined") {
    new ResizeObserver(() => renderer?.resize()).observe(container);
  }
})();
