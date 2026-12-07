// FindFix real-time job notifications.
// Job status changes are pushed from the server over SignalR (/hubs/notifications).
(function () {
    "use strict";

    const STORAGE_KEY = "findfixNotifications";
    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/notifications")
        .withAutomaticReconnect()
        .build();

    function enabled() {
        return localStorage.getItem(STORAGE_KEY) === "on";
    }

    function notify(text) {
        if (!("Notification" in window) || Notification.permission !== "granted") {
            return;
        }
        try {
            new Notification("FindFix", { body: text });
        } catch (e) {
            // Some browsers only allow notifications from a service worker; ignore quietly
        }
    }

    // On the request list pages, refresh so the status shown is never stale
    function onRequestListPage() {
        const path = window.location.pathname.toLowerCase();
        return path.indexOf("/customer/myrequests") >= 0 || path.indexOf("/technician/requests") >= 0;
    }

    connection.on("JobStatusChanged", function (payload) {
        // Accept either camelCase (default JSON protocol) or PascalCase payloads
        var message = payload && (payload.message || payload.Message);
        if (!message) {
            return;
        }
        if (enabled()) {
            notify(message);
        }
        if (onRequestListPage()) {
            window.location.reload();
        }
    });

    connection.start().catch(function (err) {
        // Logged for debugging only; the rest of the page keeps working
        console.warn("FindFix notifications unavailable:", err && err.message);
    });

    // Opt-in button used on the dashboards
    window.enableJobNotifications = function () {
        if (!("Notification" in window)) {
            alert("This browser does not support notifications.");
            return;
        }
        Notification.requestPermission().then(function (permission) {
            if (permission === "granted") {
                localStorage.setItem(STORAGE_KEY, "on");
                new Notification("FindFix", { body: "Job notifications are now on." });
            }
        });
    };
})();
