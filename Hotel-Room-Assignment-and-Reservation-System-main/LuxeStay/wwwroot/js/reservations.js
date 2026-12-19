(function () {
  const modal = document.getElementById("reservationModal");
  const openBtn = document.getElementById("newReservationBtn");
  if (!modal || !openBtn) return;

  const guestEl = document.getElementById("resGuest");
  const inEl = document.getElementById("resCheckIn");
  const outEl = document.getElementById("resCheckOut");
  const roomEl = document.getElementById("resRoom");
  const errEl = document.getElementById("resError");

  // I-load ang guests sa dropdown. Kung naay selectEmail, kana ang i-select.
  async function loadGuestOptions(selectEmail) {
    guestEl.innerHTML = "";

    try {
      const res = await fetch("/api/guests");
      const guests = await res.json();

      if (guests.length === 0) {
        guestEl.innerHTML = '<option value="">No guests yet. Click + New guest</option>';
        return;
      }

      const first = document.createElement("option");
      first.value = "";
      first.textContent = "Select a guest";
      guestEl.appendChild(first);

      guests.forEach(g => {
        const opt = document.createElement("option");
        opt.value = g.email;
        opt.dataset.name = g.name;
        opt.textContent = `${g.name} (${g.email})`;
        guestEl.appendChild(opt);
      });

      if (selectEmail) {
        const match = Array.from(guestEl.options)
          .find(o => o.value.toLowerCase() === selectEmail.toLowerCase());
        if (match) guestEl.value = match.value;
      }
    } catch (e) {
      guestEl.innerHTML = '<option value="">Failed to load guests</option>';
    }
  }

  function openModal() {
    [inEl, outEl].forEach(e => (e.value = ""));
    roomEl.innerHTML = '<option value="">Select dates first</option>';
    errEl.textContent = "";
    const t = new Date();
    inEl.min = `${t.getFullYear()}-${String(t.getMonth() + 1).padStart(2, "0")}-${String(t.getDate()).padStart(2, "0")}`;
    loadGuestOptions();
    modal.style.display = "flex";
  }

  function closeModal() {
    modal.style.display = "none";
  }

  async function loadAvailableRooms() {
    if (!inEl.value || !outEl.value) return;
    if (outEl.value <= inEl.value) {
      roomEl.innerHTML = '<option value="">Check-out must be after check-in</option>';
      return;
    }

    const res = await fetch(`/api/rooms/available?checkIn=${inEl.value}&checkOut=${outEl.value}`);
    const rooms = await res.json();

    roomEl.innerHTML = rooms.length
      ? rooms.map(r => `<option value="${r.roomNumber}">Room ${r.roomNumber} (${r.type})</option>`).join("")
      : '<option value="">No rooms available</option>';
  }

  async function save() {
    errEl.textContent = "";

    if (!guestEl.value || !inEl.value || !outEl.value || !roomEl.value) {
      errEl.textContent = "Please select a guest, dates, and a room.";
      return;
    }

    const selected = guestEl.options[guestEl.selectedIndex];

    try {
      const res = await fetch("/api/reservations", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          guestName: selected.dataset.name,
          email: guestEl.value,
          roomNumber: parseInt(roomEl.value, 10),
          checkIn: inEl.value,
          checkOut: outEl.value
        })
      });

      const data = await res.json();
      if (!res.ok) {
        errEl.textContent = data.message || "Failed to save reservation.";
        return;
      }

      closeModal();
      document.querySelector('[data-section="reservations"]').click();
      if (typeof loadGuests === "function") loadGuests();
    } catch (e) {
      errEl.textContent = "Server error: " + e.message;
    }
  }

  // "+ New guest": ablihi ang Add Guest form (parehas sa Guests page)
  document.getElementById("resNewGuestBtn").addEventListener("click", () => {
    document.getElementById("newGuestBtn").click();
  });

  // Human ma-save ang bag-ong guest, i-refresh ang dropdown ug i-select siya
  document.addEventListener("guest-added", e => {
    if (modal.style.display === "flex") loadGuestOptions(e.detail.email);
  });

  openBtn.addEventListener("click", openModal);
  document.getElementById("resCancelBtn").addEventListener("click", closeModal);
  document.getElementById("resSaveBtn").addEventListener("click", save);
  inEl.addEventListener("change", loadAvailableRooms);
  outEl.addEventListener("change", loadAvailableRooms);
})();

function refreshView() {
  const active = document.querySelector('.nav-link.active[data-section]');
  if (active) active.click();
  if (typeof loadGuests === "function") loadGuests();
}

async function checkInReservation(id) {
  if (!confirm("Check in reservation #" + id + "?")) return;

  try {
    const res = await fetch(`/api/reservations/${id}/checkin`, { method: "POST" });
    const data = await res.json();
    if (!res.ok) {
      alert(data.message || "Failed to check in.");
      return;
    }
    refreshView();
  } catch (e) {
    alert("Server error: " + e.message);
  }
}

async function checkOutReservation(id) {
  if (!confirm("Check out reservation #" + id + "?")) return;

  try {
    const res = await fetch(`/api/reservations/${id}/checkout`, { method: "POST" });
    const data = await res.json();
    if (!res.ok) {
      alert(data.message || "Failed to check out.");
      return;
    }
    refreshView();
  } catch (e) {
    alert("Server error: " + e.message);
  }
}

async function cancelReservation(id) {
  if (!confirm("Cancel reservation #" + id + "?")) return;

  try {
    const res = await fetch(`/api/reservations/${id}/cancel`, { method: "POST" });
    const data = await res.json();
    if (!res.ok) {
      alert(data.message || "Failed to cancel reservation.");
      return;
    }
    document.querySelector('[data-section="reservations"]').click();
    if (typeof loadGuests === "function") loadGuests();
  } catch (e) {
    alert("Server error: " + e.message);
  }
}



