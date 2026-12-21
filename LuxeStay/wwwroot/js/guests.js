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
    body.innerHTML = `<tr><td colspan="6">Failed to load guests: ${err.message}</td></tr>`;
  }
}

function renderGuests(list) {
  const body = document.getElementById("guestTableBody");

  if (list.length === 0) {
    body.innerHTML = `<tr><td colspan="6">No guests found.</td></tr>`;
    return;
  }

  body.innerHTML = list.map((g, i) => `
    <tr>
      <td><strong>${escapeHtml(g.name)}</strong></td>
      <td>${escapeHtml(g.email || "-")}</td>
      <td>${escapeHtml(g.phone || "-")}</td>
      <td>${g.totalReservations}</td>
      <td><strong>₱${Number(g.totalSpent).toLocaleString("en-PH")}</strong></td>
      <td>
        <button class="guest-btn" onclick="toggleHistory(${i})">View History</button>
        <button class="guest-btn" style="margin-left:6px" onclick="editGuest(${g.id})">Edit</button>
      </td>
    </tr>
    <tr id="history-${i}" class="history-row" style="display:none">
      <td colspan="6">
        <table class="history-table">
          <thead>
            <tr><th>Room</th><th>Check-in</th><th>Check-out</th><th>Nights</th><th>Price / Night</th><th>Total</th><th>Status</th></tr>
          </thead>
          <tbody>
            ${g.reservations.map(r => `
              <tr>
                <td>${escapeHtml(String(r.roomNumber))}</td>
                <td>${formatDate(r.checkIn)}</td>
                <td>${formatDate(r.checkOut)}</td>
                <td>${r.nights}</td>
                <td>₱${Number(r.pricePerNight).toLocaleString("en-PH")}</td>
                <td>₱${Number(r.total).toLocaleString("en-PH")}</td>
                <td>${escapeHtml(String(r.status ?? "-").replace("CheckedIn", "Checked in").replace("CheckedOut", "Checked out"))}</td>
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

(function () {
  const modal = document.getElementById("guestModal");
  const openBtn = document.getElementById("newGuestBtn");
  if (!modal || !openBtn) return;

  const titleEl = document.getElementById("gTitle");
  const nameEl = document.getElementById("gName");
  const emailEl = document.getElementById("gEmail");
  const phoneEl = document.getElementById("gPhone");
  const errEl = document.getElementById("gError");

  let editingId = null; // null = adding a new guest, a number = editing that guest

  function openModal(guest) {
    editingId = guest ? guest.id : null;
    titleEl.textContent = guest ? "Edit Guest" : "Add Guest";
    nameEl.value = guest ? guest.name : "";
    emailEl.value = guest ? guest.email : "";
    phoneEl.value = guest && guest.phone ? guest.phone : "";
    errEl.textContent = "";
    modal.style.display = "flex";
  }

  openBtn.addEventListener("click", () => openModal(null));

  // Called by the Edit buttons in the guest table
  window.editGuest = function (id) {
    const guest = allGuests.find(g => g.id === id);
    if (guest) openModal(guest);
  };

  document.getElementById("gCancelBtn").addEventListener("click", () => {
    modal.style.display = "none";
  });

  document.getElementById("gSaveBtn").addEventListener("click", async () => {
    errEl.textContent = "";

    if (!nameEl.value.trim() || !emailEl.value.trim()) {
      errEl.textContent = "Name and email are required.";
      return;
    }

    const isEdit = editingId !== null;

    try {
      const res = await fetch(isEdit ? "/api/guests/" + editingId : "/api/guests", {
        method: isEdit ? "PUT" : "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          fullName: nameEl.value.trim(),
          email: emailEl.value.trim(),
          phone: phoneEl.value.trim()
        })
      });

      let data = {};
      try { data = await res.json(); } catch { /* empty body */ }
      if (!res.ok) {
      errEl.textContent = data.message || `Request failed (${res.status}).`;
      return;
      }

      const savedEmail = emailEl.value.trim();
      modal.style.display = "none";
      loadGuests();

      // Only a brand-new guest needs to be selected in the New Reservation popup
      if (!isEdit) {
        document.dispatchEvent(new CustomEvent("guest-added", { detail: { email: savedEmail } }));
      }
    } catch (e) {
      errEl.textContent = "Server error: " + e.message;
    }
  });
})();