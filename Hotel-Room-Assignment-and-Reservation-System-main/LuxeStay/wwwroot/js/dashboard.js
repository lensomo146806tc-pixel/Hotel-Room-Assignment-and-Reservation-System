
document.addEventListener("DOMContentLoaded", () => {

    const API = "/api";

    const roomTable = document.getElementById("roomTable");
    const reservationTable = document.getElementById("reservationTable");
    const recentReservations = document.getElementById("recentReservations");

    const roomModal = document.getElementById("roomModal");
    const addRoomForm = document.getElementById("addRoomForm");

    const message = document.getElementById("roomFormMessage");

    // Display current date
    document.getElementById("currentDate").textContent =
        new Date().toLocaleDateString("en-PH", {
            year: "numeric",
            month: "long",
            day: "numeric"
        });

    // NAVIGATION
    document.querySelectorAll("[data-section]").forEach(link => {

        link.addEventListener("click", event => {

            event.preventDefault();

            const sectionId = link.dataset.section;

            document.querySelectorAll(".content-section")
                .forEach(section => section.classList.remove("active"));

            document.querySelectorAll(".nav-link")
                .forEach(nav => nav.classList.remove("active"));

            document.getElementById(sectionId).classList.add("active");

            if (link.classList.contains("nav-link")) {
                link.classList.add("active");
            }

            const heading = {
                overview: "Dashboard Overview",
                rooms: "Room Management",
                reservations: "Reservations",
                guests: "Guest Management",
                reports: "Reports"
            };

            document.querySelector(".topbar h2").textContent =
                heading[sectionId];

            if (sectionId === "rooms") loadRooms();
            if (sectionId === "reservations") loadReservations();
            if (sectionId === "overview") loadDashboard();
        });

    });

    // LOAD DASHBOARD STATISTICS
    async function loadDashboard() {

        try {

            const response = await fetch(`${API}/dashboard/stats`);

            if (!response.ok) throw new Error("Could not load dashboard.");

            const stats = await response.json();

            document.getElementById("totalRooms").textContent =
                stats.totalRooms;

            document.getElementById("availableRooms").textContent =
                stats.availableRooms;

            document.getElementById("occupiedRooms").textContent =
                stats.occupiedRooms;

            document.getElementById("totalReservations").textContent =
                stats.totalReservations;

            const percentage = stats.totalRooms === 0
                ? 0
                : Math.round((stats.availableRooms / stats.totalRooms) * 100);

            document.getElementById("availabilityPercent").textContent =
                percentage + "%";

            document.getElementById("availabilityBar").style.width =
                percentage + "%";

            await loadRecentReservations();

        } catch (error) {
            console.error(error);
        }
    }

    // LOAD ROOMS
    async function loadRooms() {

        try {

            const response = await fetch(`${API}/rooms`);

            if (!response.ok) throw new Error("Could not load rooms.");

            const rooms = await response.json();

            displayRooms(rooms);

        } catch (error) {

            roomTable.innerHTML =
                `<tr><td colspan="6">Unable to load rooms.</td></tr>`;

            console.error(error);
        }
    }

    // DISPLAY ROOM DATA
    function displayRooms(rooms) {

        if (rooms.length === 0) {
            roomTable.innerHTML =
                `<tr><td colspan="6">No rooms found.</td></tr>`;
            return;
        }

        roomTable.innerHTML = rooms.map(room => {

            const occupied = room.status === "Occupied";

            let guest = "-";
            if (occupied) {
                guest = `${esc(room.guest)}<br><small>until ${formatDate(room.until)}</small>`;
            } else if (room.pendingGuest) {
                guest = `<small>Reserved: ${esc(room.pendingGuest)}</small>`;
            }

            let action = "-";
            if (occupied) {
                action = `<button class="action-btn" onclick="checkOutReservation(${room.occupiedReservationId})">Check-out</button>`;
            } else if (room.pendingReservationId) {
                action = `<button class="action-btn" onclick="checkInReservation(${room.pendingReservationId})">Check-in</button>`;
            }

            return `
                <tr>
                    <td><strong>${room.roomNumber}</strong></td>
                    <td>${room.roomName}</td>
                    <td>₱${Number(room.price).toLocaleString("en-PH")}</td>
                    <td>
                        <span class="status ${occupied ? "occupied" : "available"}">
                            ${room.status}
                        </span>
                    </td>
                    <td>${guest}</td>
                    <td>${action}</td>
                </tr>
            `;
        }).join("");
    }

    // SEARCH ROOMS
    document.getElementById("roomSearch").addEventListener("input", async event => {

        const response = await fetch(`${API}/rooms`);
        const rooms = await response.json();

        const search = event.target.value.toLowerCase();

        const filtered = rooms.filter(room =>
            String(room.roomNumber).includes(search) ||
            room.roomName.toLowerCase().includes(search) ||
            room.status.toLowerCase().includes(search) ||
            (room.guest || "").toLowerCase().includes(search)
        );

        displayRooms(filtered);
    });

    // OPEN AND CLOSE MODAL
    document.getElementById("openRoomModal").addEventListener("click", () => {
        roomModal.classList.add("show");
        message.textContent = "";
    });

    document.getElementById("closeRoomModal").addEventListener("click", () => {
        roomModal.classList.remove("show");
    });

    roomModal.addEventListener("click", event => {
        if (event.target === roomModal) {
            roomModal.classList.remove("show");
        }
    });

    // ADD ROOM
    addRoomForm.addEventListener("submit", async event => {

        event.preventDefault();

        const roomNumber = Number(
            document.getElementById("roomNumber").value
        );

        const roomType = document.getElementById("roomType").value;

        try {

            const response = await fetch(`${API}/rooms`, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json"
                },
                body: JSON.stringify({
                    roomNumber,
                    roomType
                })
            });

            const result = await response.json();

            if (!response.ok) throw new Error(result.message);

            message.textContent = result.message;
            message.className = "form-message success";

            addRoomForm.reset();

            await loadRooms();
            await loadDashboard();

            setTimeout(() => {
                roomModal.classList.remove("show");
                message.textContent = "";
            }, 900);

        } catch (error) {

            message.textContent = error.message;
            message.className = "form-message error";
        }
    });

    // LOAD RESERVATIONS
    async function loadReservations() {

        try {

            const response = await fetch(`${API}/reservations`);

            if (!response.ok) throw new Error("Could not load reservations.");

            const reservations = await response.json();

            if (reservations.length === 0) {
                reservationTable.innerHTML =
                    `<tr><td colspan="11">No reservations found.</td></tr>`;
                return;
            }

            reservationTable.innerHTML = reservations.map(item => `
                <tr>
                    <td>#${item.reservationId}</td>
                    <td>${esc(item.guestName)}</td>
                    <td>${esc(item.email)}</td>
                    <td>${item.roomNumber}</td>
                    <td>${formatDate(item.checkIn)}</td>
                    <td>${formatDate(item.checkOut)}</td>
                    <td>${item.nights}</td>
                    <td>₱${Number(item.pricePerNight).toLocaleString("en-PH")}</td>
                    <td><strong>₱${Number(item.totalPrice).toLocaleString("en-PH")}</strong></td>
                    <td><span class="status ${statusClass(item.status)}">${statusLabel(item.status)}</span></td>
                    <td>
                        ${item.status === "Confirmed"
                            ? `<button class="action-btn" onclick="checkInReservation(${item.reservationId})">Check-in</button>
                               <button class="action-btn" onclick="cancelReservation(${item.reservationId})">Cancel</button>`
                            : item.status === "CheckedIn"
                                ? `<button class="action-btn" onclick="checkOutReservation(${item.reservationId})">Check-out</button>`
                                : ""}
                    </td>
                </tr>
            `).join("");

        } catch (error) {

            reservationTable.innerHTML =
                `<tr><td colspan="11">Unable to load reservations.</td></tr>`;

            console.error(error);
        }
    }

    // RECENT RESERVATIONS
    async function loadRecentReservations() {

        const response = await fetch(`${API}/reservations`);

        if (!response.ok) throw new Error("Could not load reservations.");

        const reservations = await response.json();

        if (reservations.length === 0) {
            recentReservations.innerHTML =
                `<tr><td colspan="4">No reservations yet.</td></tr>`;
            return;
        }

        recentReservations.innerHTML = reservations.slice(0, 5).map(item => `
            <tr>
                <td>${esc(item.guestName)}</td>
                <td>${item.roomNumber}</td>
                <td>${formatDate(item.checkIn)}</td>
                <td><span class="status ${statusClass(item.status)}">${statusLabel(item.status)}</span></td>
            </tr>
        `).join("");
    }

    function statusClass(status) {
    if (status === "Cancelled") return "occupied";
    if (status === "CheckedIn") return "available";
    if (status === "CheckedOut") return "checkedout";
    return "confirmed";
    }

    function statusLabel(status) {
        if (status === "CheckedIn") return "Checked in";
        if (status === "CheckedOut") return "Checked out";
        return status;
    }

    function esc(text) {
    const d = document.createElement("div");
    d.textContent = text ?? "";
    return d.innerHTML;
    }

    function formatDate(date) {
        return new Date(date).toLocaleDateString("en-PH", {
            year: "numeric",
            month: "short",
            day: "numeric"
        });
    }

    // INITIAL LOAD
    loadDashboard();
    loadRooms();

});