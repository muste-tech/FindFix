// Click a .ff-photo to enlarge it in the shared photo viewer.
(function () {
    "use strict";

    document.addEventListener("click", function (e) {
        const trigger = e.target.closest(".ff-photo");
        if (!trigger) {
            return;
        }

        const url = trigger.getAttribute("data-photo") || trigger.getAttribute("src");
        if (!url) {
            return;
        }

        const modalEl = document.getElementById("ffPhotoViewer");
        const image = document.getElementById("ffPhotoViewerImage");
        const title = document.getElementById("ffPhotoViewerTitle");
        if (!modalEl || !image || !title || !window.bootstrap) {
            // Without the modal, fall back to opening the picture in a new tab
            window.open(url, "_blank", "noopener");
            return;
        }

        image.src = url;
        image.alt = trigger.getAttribute("data-photo-title") || "Photo";
        title.textContent = trigger.getAttribute("data-photo-title") || "";

        window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
        e.preventDefault();
    });

    // Keep keyboard users on the same experience as mouse users
    document.addEventListener("keydown", function (e) {
        if ((e.key === "Enter" || e.key === " ") && e.target.classList.contains("ff-photo")) {
            e.preventDefault();
            e.target.click();
        }
    });
})();
