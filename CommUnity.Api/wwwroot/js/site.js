const statusBadge = document.getElementById("api-status");
const serverVersion = document.getElementById("server-version");
const logBody = document.getElementById("api-log");
const searchInput = document.getElementById("log-search");
const errorsOnly = document.getElementById("errors-only");

if (statusBadge && serverVersion && logBody && searchInput && errorsOnly) {
  const nzTime = new Intl.DateTimeFormat("en-NZ", {
    timeZone: "Pacific/Auckland",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false,
    timeZoneName: "short"
  });
  let entries = [];
  let expandedId = null;

  function renderLog() {
    const query = searchInput.value.trim().toLowerCase();
    const visible = entries.filter(entry =>
      (!errorsOnly.checked || entry.statusCode >= 400) &&
      `${entry.method} ${entry.route} ${entry.statusCode} ${entry.summary ?? ""}`.toLowerCase().includes(query));
    const rows = document.createDocumentFragment();

    if (visible.length === 0) {
      const row = document.createElement("tr");
      const cell = document.createElement("td");
      cell.colSpan = 6;
      cell.className = "empty-log";
      cell.textContent = entries.length === 0 ? "No API requests yet." : "No matching requests.";
      row.append(cell);
      rows.append(row);
    }

    for (const entry of visible) {
      const row = document.createElement("tr");
      if (entry.statusCode >= 500) row.className = "row-error";
      else if (entry.statusCode >= 400) row.className = "row-warning";
      const time = nzTime.format(new Date(entry.timestampUtc));
      const values = [time, entry.method, entry.route, entry.statusCode, `${entry.durationMs} ms`];
      values.forEach((value, index) => {
        const cell = document.createElement("td");
        cell.textContent = value;
        if (index === 3) cell.className = entry.statusCode >= 500 ? "status-error" : entry.statusCode >= 400 ? "status-warning" : "status-ok";
        row.append(cell);
      });
      const details = document.createElement("td");
      if (entry.summary) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "detail-button";
        button.textContent = expandedId === entry.id ? "Hide" : "View";
        button.setAttribute("aria-expanded", String(expandedId === entry.id));
        button.setAttribute("aria-label", `Details for ${entry.method} ${entry.route}, status ${entry.statusCode}`);
        button.addEventListener("click", () => {
          expandedId = expandedId === entry.id ? null : entry.id;
          renderLog();
        });
        details.append(button);
      }
      row.append(details);
      rows.append(row);

      if (expandedId === entry.id && entry.summary) {
        const detailRow = document.createElement("tr");
        detailRow.className = "detail-row";
        const detailCell = document.createElement("td");
        detailCell.colSpan = 6;
        detailCell.textContent = entry.summary;
        detailRow.append(detailCell);
        rows.append(detailRow);
      }
    }

    logBody.replaceChildren(rows);
  }

  async function refreshStatus() {
    try {
      const response = await fetch("/api/health", { cache: "no-store" });
      statusBadge.textContent = response.ok ? "Reachable" : "API error";
      statusBadge.className = `status-badge ${response.ok ? "is-ready" : "is-error"}`;
    } catch {
      statusBadge.textContent = "Unreachable";
      statusBadge.className = "status-badge is-error";
    }
  }

  async function refreshVersion() {
    try {
      const response = await fetch("/api/version", { cache: "no-store" });
      if (!response.ok) throw new Error("Version request failed");
      const version = await response.json();
      const migrationCount = version.databaseVersion ?? version.version;
      serverVersion.textContent = migrationCount == null ? "Unknown" : String(migrationCount);
    } catch {
      serverVersion.textContent = "Unavailable";
    }
  }

  async function refreshLog() {
    try {
      const response = await fetch("/?handler=Log", { cache: "no-store" });
      if (!response.ok) throw new Error("Log request failed");
      entries = await response.json();
      renderLog();
    } catch {
      const cell = logBody.querySelector(".empty-log");
      if (cell && entries.length === 0) cell.textContent = "Unable to load requests.";
    }
  }

  async function poll(action, intervalMs) {
    await action();
    setTimeout(() => poll(action, intervalMs), intervalMs);
  }

  searchInput.addEventListener("input", renderLog);
  errorsOnly.addEventListener("change", renderLog);
  poll(refreshStatus, 15000);
  refreshVersion();
  poll(refreshLog, 5000);
}
