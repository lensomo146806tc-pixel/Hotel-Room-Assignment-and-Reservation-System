(function () {
  const link = document.querySelector('.nav-link[data-section="reports"]');
  if (!link) return;

  const fromEl = document.getElementById("repFrom");
  const toEl = document.getElementById("repTo");

  const peso = n => "₱" + Number(n || 0).toLocaleString("en-PH");
  const day = d => String(d).slice(0, 10);
  const fmt = d => new Date(d).toLocaleDateString("en-PH", { year: "numeric", month: "short", day: "numeric" });
  const label = s => s === "CheckedIn" ? "Checked in" : s === "CheckedOut" ? "Checked out" : s;
  const esc = t => {
    const d = document.createElement("div");
    d.textContent = t ?? "";
    return d.innerHTML;
  };

  async function loadReport() {
    const body = document.getElementById("repBody");

    try {
      const [rRes, sRes] = await Promise.all([
        fetch("/api/reservations"),
        fetch("/api/dashboard/stats")
      ]);
      if (!rRes.ok || !sRes.ok) throw new Error("Server error");

      const all = await rRes.json();
      const stats = await sRes.json();

      // Filter pinaagi sa check-in date
      const from = fromEl.value;
      const to = toEl.value;
      const list = all.filter(r => {
        const d = day(r.checkIn);
        return (!from || d >= from) && (!to || d <= to);
      });

      // Summary cards
      const revenue = list
        .filter(r => r.status !== "Cancelled")
        .reduce((sum, r) => sum + Number(r.totalPrice), 0);
      const cancelled = list.filter(r => r.status === "Cancelled").length;
      const pct = stats.totalRooms === 0
        ? 0
        : Math.round((stats.occupiedRooms / stats.totalRooms) * 100);

      document.getElementById("repTotal").textContent = list.length;
      document.getElementById("repRevenue").textContent = peso(revenue);
      document.getElementById("repCancelled").textContent = cancelled;
      document.getElementById("repOccupancy").textContent = pct + "%";
      document.getElementById("repOccupancyNote").textContent =
        `${stats.occupiedRooms} of ${stats.totalRooms} rooms occupied`;

      // Status breakdown
      const statuses = ["Confirmed", "CheckedIn", "CheckedOut", "Cancelled"];
      document.getElementById("repStatus").innerHTML = statuses.map(s =>
        `<tr><td>${label(s)}</td><td><strong>${list.filter(r => r.status === s).length}</strong></td></tr>`
      ).join("");

      // Details
      if (list.length === 0) {
        body.innerHTML = `<tr><td colspan="8">No reservations found for this period.</td></tr>`;
      } else {
        body.innerHTML = list.map(r => `
          <tr>
            <td>#${r.reservationId}</td>
            <td>${esc(r.guestName)}</td>
            <td>${r.roomNumber}</td>
            <td>${fmt(r.checkIn)}</td>
            <td>${fmt(r.checkOut)}</td>
            <td>${r.nights}</td>
            <td>${peso(r.totalPrice)}</td>
            <td>${label(r.status)}</td>
          </tr>`).join("");
      }

      // Title sa print
      const range = (from || to)
        ? `Check-in: ${from || "start"} to ${to || "latest"}`
        : "All dates";
      document.getElementById("reportRange").textContent =
        `${range}. Generated on ${new Date().toLocaleDateString("en-PH", { year: "numeric", month: "long", day: "numeric" })}`;

    } catch (e) {
      body.innerHTML = `<tr><td colspan="8">Unable to load report: ${e.message}</td></tr>`;
    }
  }

  link.addEventListener("click", loadReport);
  document.getElementById("repApply").addEventListener("click", loadReport);
  document.getElementById("repClear").addEventListener("click", () => {
    fromEl.value = "";
    toEl.value = "";
    loadReport();
  });
  document.getElementById("repPrint").addEventListener("click", () => window.print());
})();