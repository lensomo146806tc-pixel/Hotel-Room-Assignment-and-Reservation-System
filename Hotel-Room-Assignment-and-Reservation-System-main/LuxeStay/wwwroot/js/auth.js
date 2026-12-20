(() => {
    const API = "/api";

    // Kung mo-expire ang session o wala naka-login, balik sa login page
    const originalFetch = window.fetch.bind(window);
    window.fetch = async (...args) => {
        const response = await originalFetch(...args);
        if (response.status === 401) window.location.href = "index.html";
        return response;
    };

    document.getElementById("logoutLink").addEventListener("click", async event => {
        event.preventDefault();
        await fetch(`${API}/auth/logout`, { method: "POST" });
        window.location.href = "index.html";
    });

    (async () => {
        const response = await fetch(`${API}/auth/me`);
        if (!response.ok) return;

        const me = await response.json();
        const permissions = me.permissions || [];

        // I-hide ang dili para sa role
        document.querySelectorAll("[data-permission]").forEach(el => {
            if (!permissions.includes(el.dataset.permission)) el.style.display = "none";
        });

        document.getElementById("userName").textContent = me.fullName;
        document.getElementById("userRole").textContent = me.role;
        document.getElementById("userAvatar").textContent = me.fullName.charAt(0).toUpperCase();
        document.getElementById("welcomeText").textContent = `WELCOME BACK, ${me.fullName.toUpperCase()}`;
    })();
})();