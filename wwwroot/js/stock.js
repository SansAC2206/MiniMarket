/* ─────────────────────────────────────────────────────────────
   Управление остатком товара на странице товаров (для сотрудников).
   После изменения сервер возвращает актуальные значения, и строка
   таблицы обновляется без перезагрузки страницы.
   ───────────────────────────────────────────────────────────── */

/** Изменяет остаток на указанную величину. */
async function adjustStock(id, delta) {
    const response = await postForm("/Products/AdjustStock", { productId: id, delta });
    if (!response.ok || !isJsonResponse(response)) return;

    updateRow(id, await response.json());
}

/** Устанавливает точный остаток. */
async function setStock(id, stock) {
    const response = await postForm("/Products/SetStock", { productId: id, stock });
    if (!response.ok || !isJsonResponse(response)) return;

    updateRow(id, await response.json());
}

/**
 * Обновляет строку таблицы после изменения остатка.
 * @param {number} id Идентификатор товара.
 * @param {object} data Ответ сервера: stock, isDiscounted, discountPercent, basePrice, effectivePrice.
 */
function updateRow(id, data) {
    const row = document.querySelector(`tr[data-product-id="${id}"]`);
    if (!row) return;

    const stockInput = row.querySelector(".stock-input");
    if (stockInput) stockInput.value = data.stock;

    // Индикатор скидки: процент приходит с сервера, чтобы не дублировать
    // ставку скидки в разметке и в скрипте.
    const indicator = row.querySelector(".discount-indicator");
    if (indicator) {
        indicator.textContent = data.isDiscounted ? `−${data.discountPercent}%` : "—";
        indicator.classList.toggle("on", data.isDiscounted);
    }

    // Ячейку с ценой помечаем атрибутом data-price-cell;
    // если атрибута нет, берём четвёртую колонку таблицы.
    const priceCell = row.querySelector("[data-price-cell]") || row.children[3];
    if (!priceCell) return;

    const base = data.basePrice.toLocaleString("ru-RU") + " ₽";
    const effective = data.effectivePrice.toLocaleString("ru-RU") + " ₽";

    if (data.isDiscounted) {
        priceCell.innerHTML = `<s class="old-price">${base}</s> <span class="discount-price">${effective}</span>`;
    } else {
        priceCell.textContent = base;
    }
}

/* ─── Делегированные обработчики: работают и для строк, добавленных позже ─── */

document.addEventListener("click", async (e) => {
    const button = e.target.closest(".stock-btn");
    if (!button) return;

    e.preventDefault();
    const delta = button.dataset.action === "inc" ? 1 : -1;
    await adjustStock(button.dataset.id, delta);
});

document.addEventListener("change", async (e) => {
    const input = e.target.closest(".stock-input");
    if (!input) return;

    const value = parseInt(input.value, 10);
    if (isNaN(value) || value < 0) {
        input.value = 0;
        return;
    }

    await setStock(input.dataset.id, value);
});