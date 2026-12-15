(function () {
  const modal = document.getElementById("reservationModal");
  const openBtn = document.getElementById("newReservationBtn");
  if (!modal || !openBtn) return;

  const nameEl = document.getElementById("resGuestName");
  const emailEl = document.getElementById("resEmail");
  const inEl = document.getElementById("resCheckIn");
  const outEl = document.getElementById("resCheckOut");
  const roomEl = document.getElementById("resRoom");
  const errEl = document.getElementById("resError");

  function openModal() {
    [nameEl, emailEl, inEl, outEl].forEach(e => (e.value = ""));
    roomEl.innerHTML = '<option value="">Select dates first</option>';
    errEl.textContent = "";
    inEl.min = new Date().toISOString().split("T")[0];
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

    if (!nameEl.value.trim() || !emailEl.value.trim() || !inEl.value || !outEl.value || !roomEl.value) {
      errEl.textContent = "Please fill in all fields.";
      return;
    }

    try {
      const res = await fetch("/api/reservations", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          guestName: nameEl.value.trim(),
          email: emailEl.value.trim(),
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
      location.reload(); // pinakasayon: i-refresh aron mo-update ang tables
    } catch (e) {
      errEl.textContent = "Server error: " + e.message;
    }
  }

  openBtn.addEventListener("click", openModal);
  document.getElementById("resCancelBtn").addEventListener("click", closeModal);
  document.getElementById("resSaveBtn").addEventListener("click", save);
  inEl.addEventListener("change", loadAvailableRooms);
  outEl.addEventListener("change", loadAvailableRooms);
})();