(function () {
  const link = document.querySelector('.nav-link[data-section="reports"]');
  if (!link) return;

  const fromEl = document.getElementById("repFrom");
  const toEl = document.getElementById("repTo");

  const peso = n => "₱" + Number(n || 0).toLocaleString("en-PH");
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
      const from = fromEl.value;
      const to = toEl.value;

      // The server filters by check-in date and does the counting and revenue totals
      const query = new URLSearchParams();
      if (from) query.set("from", from);
      if (to) query.set("to", to);

      const [rRes, sRes] = await Promise.all([
        fetch("/api/reports/reservations?" + query),
        fetch("/api/dashboard/stats")
      ]);
      if (rRes.status === 403) throw new Error("Only Admins can view reports.");
      if (!rRes.ok || !sRes.ok) throw new Error("Server error");

      const report = await rRes.json();
      const stats = await sRes.json();
      const list = report.reservations;

      const pct = stats.totalRooms === 0
        ? 0
        : Math.round((stats.occupiedRooms / stats.totalRooms) * 100);

      // Summary cards
      document.getElementById("repTotal").textContent = report.totalReservations;
      document.getElementById("repRevenue").textContent = peso(report.totalRevenue);
      document.getElementById("repCancelled").textContent = report.cancelled;
      document.getElementById("repOccupancy").textContent = pct + "%";
      document.getElementById("repOccupancyNote").textContent =
        `${stats.occupiedRooms} of ${stats.totalRooms} rooms occupied`;

      // Status breakdown
      const counts = {
        Confirmed: report.confirmed,
        CheckedIn: report.checkedIn,
        CheckedOut: report.checkedOut,
        Cancelled: report.cancelled
      };
      document.getElementById("repStatus").innerHTML = Object.keys(counts).map(s =>
        `<tr><td>${label(s)}</td><td><strong>${counts[s]}</strong></td></tr>`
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