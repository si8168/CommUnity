"use strict";

(() => {
  const styleUrl = "https://tiles.openfreemap.org/styles/liberty";
  let map;
  let mapPromise;
  window.reportMapError = "";

  function withTimeout(promise, milliseconds) {
    let timer;
    const timeout = new Promise((_, reject) => {
      timer = setTimeout(() => reject(new Error("Map preview timed out.")), milliseconds);
    });
    return Promise.race([promise, timeout]).finally(() => clearTimeout(timer));
  }

  async function getMap(longitude, latitude) {
    if (map) return map;
    if (!mapPromise) {
      mapPromise = (async () => {
        const gl = window.maplibregl;
        if (!gl) throw new Error("MapLibre library unavailable.");
        const created = new gl.Map({
          container: "map", style: styleUrl, center: [longitude, latitude], zoom: 15,
          interactive: false, attributionControl: false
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

  window.renderReportMapPreview = (latitude, longitude, version) => {
    void (async () => {
      try {
        window.reportMapError = "";
        if (!Number.isFinite(latitude) || !Number.isFinite(longitude))
          throw new Error("Invalid report location.");
        const view = await getMap(longitude, latitude);
        view.resize();
        view.jumpTo({ center: [longitude, latitude], zoom: 15 });
        await withTimeout(new Promise(resolve => {
          if (view.areTilesLoaded()) resolve();
          else view.once("idle", resolve);
        }), 10000);
        window.location.href = "communitymap://ready/" + version;
      } catch (error) {
        console.warn("MapLibre preview unavailable.", error);
        window.reportMapError = error instanceof Error ? error.message : String(error);
        window.location.href = "communitymap://failed/" + version;
      }
    })();
  };
})();
