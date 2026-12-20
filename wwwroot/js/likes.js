/* ─────────────────────────────────────────────────────────────
   Лайки товаров. Доступны только авторизованным пользователям,
   поэтому запрос помечается как AJAX: на такой запрос сервер
   отвечает 401 вместо перенаправления на форму входа.
   ───────────────────────────────────────────────────────────── */

document.addEventListener("click", async (e) => {
    const button = e.target.closest(".like-btn");
    if (!button) return;

    e.preventDefault();

    const response = await postForm("/Likes/Toggle", { productId: button.dataset.id });

    // Сессия истекла: отправляем на вход, сохранив страницу для возврата.
    if (response.status === 401) {
        window.location.href =
            "/Account/Login?returnUrl=" + encodeURIComponent(location.pathname);
        return;
    }

    if (!response.ok || !isJsonResponse(response)) return;

    const data = await response.json();

    // Сервер отвечает ok: false, если товар не найден — состояние кнопки не трогаем.
    if (!data.ok) {
        showToast(data.error || "Не удалось поставить лайк", "error");
        return;
    }

    button.classList.toggle("liked", data.liked);

    const heart = button.querySelector(".heart");
    if (heart) heart.textContent = data.liked ? "♥" : "♡";

    const counter = button.querySelector(".like-count");
    if (counter) counter.textContent = data.count;
});