"use strict";

(() => {
  const mapLibreBase = "https://unpkg.com/maplibre-gl@6.17.0/dist/";
  const styleUrl = "https://tiles.openfreemap.org/styles/positron";
  let map;
  let mapPromise;
  window.reportSnapshotData = "";

  function withTimeout(promise, milliseconds) {
    let timer;
    const timeout = new Promise((_, reject) => {
      timer = setTimeout(() => reject(new Error("Map snapshot timed out.")), milliseconds);
    });
    return Promise.race([promise, timeout]).finally(() => clearTimeout(timer));
  }

  function loadStylesheet(url) {
    return new Promise((resolve, reject) => {
      const link = document.createElement("link");
      link.rel = "stylesheet";
      link.onload = resolve;
      link.onerror = reject;
      link.href = url;
      document.head.appendChild(link);
    });
  }

  function hasMapDetail(canvas) {
    const sample = document.createElement("canvas");
    sample.width = 28;
    sample.height = 18;
    const context = sample.getContext("2d", { willReadFrequently: true });
    context.drawImage(canvas, 0, 0, sample.width, sample.height);
    const pixels = context.getImageData(0, 0, sample.width, sample.height).data;
    let opaque = 0;
    let min = 255;
    let max = 0;
    for (let i = 0; i < pixels.length; i += 4) {
      if (pixels[i + 3] < 200) continue;
      opaque++;
      const brightness = (pixels[i] + pixels[i + 1] + pixels[i + 2]) / 3;
      min = Math.min(min, brightness);
      max = Math.max(max, brightness);
    }
    return opaque > sample.width * sample.height / 2 && max - min > 8;
  }

  async function getMap(longitude, latitude) {
    if (map) return map;
    if (!mapPromise) {
      mapPromise = (async () => {
        const [gl] = await withTimeout(Promise.all([
          import(mapLibreBase + "maplibre-gl.mjs"),
          loadStylesheet(mapLibreBase + "maplibre-gl.css")
        ]), 10000);
        const created = new gl.Map({
          container: "map", style: styleUrl, center: [longitude, latitude], zoom: 15,
          interactive: false, attributionControl: false, preserveDrawingBuffer: true
        });
        try {
          await withTimeout(new Promise(resolve => created.once("load", resolve)), 12000);
          map = created;
          return map;
        } catch (error) {
          created.remove();
          throw error;
        }
      })().catch(error => {
        mapPromise = null;
        throw error;
      });
    }
    return mapPromise;
  }

  window.renderReportMapSnapshot = (latitude, longitude, version) => {
    void (async () => {
      let mapIsDrawn = false;
      try {
        if (!Number.isFinite(latitude) || !Number.isFinite(longitude))
          throw new Error("Invalid report location.");
        const view = await getMap(longitude, latitude);
        view.resize();
        view.jumpTo({ center: [longitude, latitude], zoom: 15 });
        const idle = new Promise(resolve => {
          if (view.areTilesLoaded()) resolve();
          else view.once("idle", resolve);
        });
        await withTimeout(idle, 10000);
        await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
        mapIsDrawn = true;
        const data = view.getCanvas().toDataURL("image/png");
        if (!data.startsWith("data:image/png;base64,") || data.length < 500)
          throw new Error("Map snapshot was empty.");
        if (!hasMapDetail(view.getCanvas())) {
          mapIsDrawn = false;
          throw new Error("Map tiles did not appear in the snapshot.");
        }
        window.reportSnapshotData = data;
        window.location.href = "communitysnapshot://ready/" + version;
      } catch (error) {
        console.warn("MapLibre snapshot unavailable.", error);
        window.reportSnapshotData = "";
        // A WebGL canvas can be visible while its PNG export is blocked.
        // Keep that noninteractive MapLibre view as the preview in that case.
        window.location.href = "communitysnapshot://" +
          (mapIsDrawn ? "live" : "failed") + "/" + version;
      }
    })();
  };
})();
