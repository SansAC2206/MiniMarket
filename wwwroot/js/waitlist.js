/* ─────────────────────────────────────────────────────────────
   Лист ожидания: подписка на поступление товара и отказ от неё.
   ───────────────────────────────────────────────────────────── */

document.addEventListener("click", async (e) => {
    const button = e.target.closest(".waitlist-btn");
    if (!button) return;

    e.preventDefault();

    const response = await postForm("/Waitlist/Toggle", { productId: button.dataset.id });

    if (response.status === 401) {
        window.location.href =
            "/Account/Login?returnUrl=" + encodeURIComponent(location.pathname);
        return;
    }

    if (!response.ok || !isJsonResponse(response)) return;

    const data = await response.json();

    // Например, товар уже появился в наличии — ждать его больше не нужно.
    if (!data.ok) {
        showToast(data.error || "Не удалось изменить подписку", "error");
        return;
    }

    button.classList.toggle("subscribed", data.subscribed);
    button.textContent = data.subscribed
        ? "✓ В листе ожидания"
        : "🔔 Сообщить о поступлении";
});