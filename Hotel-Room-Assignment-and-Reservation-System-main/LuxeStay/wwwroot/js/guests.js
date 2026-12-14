let allGuests = [];

async function loadGuests() {
  const body = document.getElementById("guestTableBody");
  if (!body) return;

  try {
    const res = await fetch("/api/guests");
    if (!res.ok) throw new Error("Server error " + res.status);
    allGuests = await res.json();
    renderGuests(allGuests);
  } catch (err) {
    body.innerHTML = `<tr><td colspan="4">Failed to load guests: ${err.message}</td></tr>`;
  }
}

function renderGuests(list) {
  const body = document.getElementById("guestTableBody");

  if (list.length === 0) {
    body.innerHTML = `<tr><td colspan="4">No guests found.</td></tr>`;
    return;
  }

  body.innerHTML = list.map((g, i) => `
    <tr>
      <td><strong>${escapeHtml(g.name)}</strong></td>
      <td>${escapeHtml(g.email || "-")}</td>
      <td>${g.totalReservations}</td>
      <td><button class="guest-btn" onclick="toggleHistory(${i})">View History</button></td>
    </tr>
    <tr id="history-${i}" class="history-row" style="display:none">
      <td colspan="4">
        <table class="history-table">
          <thead>
            <tr><th>Room</th><th>Check-in</th><th>Check-out</th><th>Status</th></tr>
          </thead>
          <tbody>
            ${g.reservations.map(r => `
              <tr>
                <td>${escapeHtml(String(r.roomNumber))}</td>
                <td>${formatDate(r.checkIn)}</td>
                <td>${formatDate(r.checkOut)}</td>
                <td>${escapeHtml(String(r.status ?? "-"))}</td>
              </tr>`).join("")}
          </tbody>
        </table>
      </td>
    </tr>
  `).join("");
}

function toggleHistory(i) {
  const row = document.getElementById("history-" + i);
  row.style.display = row.style.display === "none" ? "table-row" : "none";
}

function formatDate(d) {
  if (!d) return "-";
  return new Date(d).toLocaleDateString("en-US", {
    year: "numeric", month: "short", day: "numeric"
  });
}

function escapeHtml(text) {
  const div = document.createElement("div");
  div.textContent = text ?? "";
  return div.innerHTML;
}

document.addEventListener("DOMContentLoaded", () => {
  loadGuests();

  const search = document.getElementById("guestSearch");
  if (search) {
    search.addEventListener("input", e => {
      const q = e.target.value.toLowerCase();
      renderGuests(allGuests.filter(g =>
        (g.name || "").toLowerCase().includes(q) ||
        (g.email || "").toLowerCase().includes(q)
      ));
    });
  }
});