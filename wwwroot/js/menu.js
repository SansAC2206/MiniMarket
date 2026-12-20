/* ─────────────────────────────────────────────────────────────
   Выпадающие меню в шапке: профиль и уведомления.
   Открытое меню закрывается при клике вне его и по клавише Escape.
   ───────────────────────────────────────────────────────────── */

/** Закрывает все открытые меню. */
function closeAllMenus() {
    document
        .querySelectorAll(".menu-wrap.open")
        .forEach((wrap) => wrap.classList.remove("open"));
}

document.addEventListener("click", (e) => {
    // Клик по кнопке-переключателю: закрываем остальные меню
    // и переключаем то, к которому относится кнопка.
    const toggle = e.target.closest(".menu-toggle, #notifBtn");

    if (toggle) {
        e.preventDefault();

        const wrap = toggle.closest(".menu-wrap");
        const wasOpen = wrap.classList.contains("open");

        closeAllMenus();

        if (!wasOpen) wrap.classList.add("open");
        return;
    }

    // Клик вне любого меню — закрываем всё.
    if (!e.target.closest(".menu-wrap")) closeAllMenus();
});

document.addEventListener("keydown", (e) => {
    if (e.key === "Escape") closeAllMenus();
});