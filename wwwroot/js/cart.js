/* ─────────────────────────────────────────────────────────────
   Корзина: добавление, удаление и изменение количества товара.
   Все действия выполняются по AJAX и получают ответ в формате JSON.
   Токен защиты от подделки запросов передаётся в заголовке
   RequestVerificationToken — это имя по умолчанию для ASP.NET Core.
   ───────────────────────────────────────────────────────────── */

/** Показывает текущее состояние корзины в шапке и в нижней панели. */
function renderCartState(count, total) {
    const badge = document.getElementById("cartCount");
    if (badge) badge.textContent = count;

    const totalElement = document.getElementById("cartTotal");
    if (totalElement) totalElement.textContent = total.toLocaleString("ru-RU") + " ₽";

    const bottomBadge = document.getElementById("bottomCartCount");
    if (bottomBadge) {
        bottomBadge.textContent = count;
        bottomBadge.style.display = count > 0 ? "block" : "none";
    }
}

/** Короткая подсветка значка корзины после удачного добавления. */
function pulseCartBadge() {
    const badge = document.getElementById("cartCount");
    if (!badge) return;

    badge.classList.remove("pulse");
    void badge.offsetWidth; // принудительный пересчёт стилей, чтобы анимация проигралась заново
    badge.classList.add("pulse");
}

/** Запрашивает у сервера актуальное состояние корзины. */
async function refreshCart() {
    try {
        const response = await fetch("/Cart/GetCart");
        if (!response.ok) return;

        const data = await response.json();
        renderCartState(data.count, data.total);
    } catch {
        // Сеть недоступна — оставляем на экране прежние значения.
    }
}

/** Отправляет POST-запрос с токеном защиты от подделки запросов. */
async function post(url, data) {
    const body = new FormData();
    for (const key in data) body.append(key, data[key]);

    return fetch(url, {
        method: "POST",
        body,
        headers: { RequestVerificationToken: csrfToken() },
    });
}

/**
 * Добавляет товар в корзину.
 * Вызывается как из разметки карточек, так и из делегированного обработчика.
 */
async function addToCart(id) {
    const response = await post("/Cart/Add", { productId: id });
    if (!response.ok) return;

    const data = await response.json();
    if (!data.ok) {
        showToast(data.error || "Не удалось добавить товар", "error");
        return;
    }

    renderCartState(data.count, data.total);
    pulseCartBadge();
}

/* ─── Делегированные обработчики: работают и для карточек,
       добавленных на страницу позже ─── */
document.addEventListener("click", async (e) => {
    const addButton = e.target.closest(".add-to-cart");
    if (addButton) {
        e.preventDefault();
        await addToCart(addButton.dataset.id);
        return;
    }

    const removeButton = e.target.closest(".remove-from-cart");
    if (removeButton) {
        e.preventDefault();
        await post("/Cart/Remove", { productId: removeButton.dataset.id });
        location.reload(); // таблицу корзины проще перерисовать целиком
    }
});

document.addEventListener("DOMContentLoaded", refreshCart);

/* ─── Управление количеством на странице корзины ─── */
document.addEventListener("click", async (e) => {
    const button = e.target.closest(".qty-btn");
    if (!button) return;

    e.preventDefault();

    const id = button.dataset.id;

    // Поле ищем внутри своего блока .qty-control: на странице есть и таблица
    // для компьютера, и карточки для телефона с одинаковыми data-id.
    const control = button.closest(".qty-control");
    const input = control ? control.querySelector(".qty-input") : null;
    if (!input) return;

    let value = parseInt(input.value, 10) || 1;
    if (button.dataset.action === "inc") value++;
    else if (button.dataset.action === "dec") value--;
    if (value < 1) value = 1;

    input.value = value;
    await updateQuantity(id, value);
});

document.addEventListener("change", async (e) => {
    const input = e.target.closest(".qty-input");
    if (!input) return;

    const id = input.dataset.id;
    let value = parseInt(input.value, 10);
    if (isNaN(value) || value < 1) {
        value = 1;
        input.value = 1;
    }

    await updateQuantity(id, value);
});

/** Меняет количество товара и обновляет строку и итоги без перезагрузки страницы. */
async function updateQuantity(id, qty) {
    const response = await post("/Cart/UpdateQuantity", { productId: id, qty });
    if (!response.ok) return;

    const data = await response.json();
    if (!data.ok) {
        // Например, на складе не хватает товара — возвращаем актуальные значения.
        showToast(data.error || "Не удалось изменить количество", "error");
        location.reload();
        return;
    }

    // Сумма строки встречается и в таблице, и в карточке для телефона,
    // поэтому обновляем все элементы с этим товаром.
    document
        .querySelectorAll(`[data-row-total="${id}"]`)
        .forEach((el) => (el.textContent = data.itemTotalFormatted));

    const summaryTotal = document.getElementById("cartTotalSummary");
    if (summaryTotal) summaryTotal.textContent = data.totalFormatted;

    // В ответе уже есть новые итоги, поэтому отдельный запрос GetCart не нужен.
    renderCartState(data.count, data.total);
}