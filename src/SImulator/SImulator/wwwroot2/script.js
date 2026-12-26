globalThis.siWebPause = {
    receive(paused, send) {
        this.clear();
        const button = document.createElement("button");
        button.id = "simulator-web-pause";
        button.type = "button";
        button.textContent = paused ? "Продолжить игру" : "Пауза";
        button.style.cssText = "position:fixed;left:.5rem;top:.5rem;z-index:9999;padding:.5rem";
        button.onclick = async () => {
            button.disabled = true;
            try {
                if (!await send(!paused)) this.clear();
            } catch {
                globalThis.siHostlessAppeals.showStatus("Не удалось изменить паузу");
            } finally {
                button.disabled = false;
            }
        };
        document.body.append(button);
    },
    clear() {
        document.getElementById("simulator-web-pause")?.remove();
    }
};

// The web client forwards the current player's appeal options over its existing game connection.
globalThis.siHostlessAppeals = {
    receive(payload, requestAppeal) {
        const phase = JSON.parse(payload);
        this.clear();
        if (!phase) {
            return;
        }

        const panel = document.createElement("section");
        panel.id = "hostless-appeals";
        panel.setAttribute("aria-label", "Оспаривание ответов");
        Object.assign(panel.style, {
            position: "fixed", right: "0.5rem", top: "0.5rem", zIndex: "9999",
            padding: "0.6rem", maxWidth: "90vw", maxHeight: "42vh", overflowY: "auto",
            color: "#fff", background: "#18243d", font: "16px system-ui"
        });

        const button = document.createElement("button");
        button.type = "button";
        button.textContent = phase.claimed ? "Подтвердить" : "Оспорить";
        button.style.padding = "0.5rem 0.75rem";
        const submit = async numbers => {
            button.disabled = true;
            try {
                if (!(await requestAppeal(phase.id + ":" + numbers))) {
                    this.showStatus("Оспаривание закрыто");
                }
            } catch {
                this.showStatus("Не удалось отправить оспаривание");
            } finally {
                button.disabled = false;
            }
        };

        if (!phase.claimed) {
            button.addEventListener("click", () => submit(""));
            panel.append(button);
        } else {
            const description = document.createElement("div");
            description.textContent = phase.revealed ? "Засчитать ответы" : "Перепроверить ответы";
            panel.append(description);
            for (const player of phase.players) {
                const row = document.createElement("div");
                const answer = player.answer == null ? "" : `: ${player.answer} (${player.points})`;
                row.textContent = `${player.number}. ${player.name}${answer}`;
                row.style.overflowWrap = "anywhere";
                panel.append(row);
            }

            const form = document.createElement("form");
            const label = document.createElement("label");
            label.textContent = "Номера игроков";
            label.htmlFor = "appeal-players";
            const input = document.createElement("input");
            input.id = "appeal-players";
            input.type = "text";
            input.placeholder = "1, 2,3 или 1-5";
            input.required = true;
            input.maxLength = 256;
            input.autocomplete = "off";
            input.style.cssText = "display:block;width:100%;box-sizing:border-box;font:inherit;margin:0.4rem 0;padding:0.4rem";
            button.type = "submit";
            form.append(label, input, button);
            form.addEventListener("submit", event => {
                event.preventDefault();
                if (input.value.trim()) {
                    submit(input.value.trim());
                }
            });
            panel.append(form);
        }
        document.body.append(panel);
    },

    clear() {
        document.getElementById("hostless-appeals")?.remove();
    },

    showStatus(message) {
        document.getElementById("hostless-appeal-result")?.remove();
        const status = document.createElement("p");
        status.id = "hostless-appeal-result";
        status.setAttribute("role", "status");
        status.textContent = message;
        Object.assign(status.style, {
            position: "fixed", right: "0.5rem", bottom: "0.5rem", zIndex: "10000", whiteSpace: "pre-line",
            padding: "0.5rem", color: "#fff", background: "#18243d"
        });
        document.body.append(status);
        window.setTimeout(() => status.remove(), 5_000);
    }
};

globalThis.siHostlessQuestionSelection = {
    receive(payload, selectQuestion) {
        this.clear();
        const selection = JSON.parse(payload);
        if (!selection) {
            return;
        }

        const panel = document.createElement("section");
        panel.id = "hostless-question-selection";
        panel.setAttribute("aria-label", "Выбор вопроса");
        const title = document.createElement("h2");
        title.textContent = "Выберите вопрос";
        const table = document.createElement("table");
        table.setAttribute("aria-label", "Темы и стоимость вопросов");
        const status = document.createElement("p");
        status.setAttribute("role", "status");
        const buttons = [];

        selection.themes.forEach((theme, themeIndex) => {
            const row = table.insertRow();
            const label = document.createElement("th");
            label.scope = "row";
            label.textContent = theme.name;
            row.append(label);
            theme.prices.forEach((price, questionIndex) => {
                const cell = row.insertCell();
                if (price === null) {
                    return;
                }

                const button = document.createElement("button");
                button.type = "button";
                button.textContent = price;
                button.setAttribute("aria-label", `${theme.name}, ${price}`);
                button.addEventListener("click", async () => {
                    buttons.forEach(item => { item.disabled = true; });
                    status.textContent = "";
                    try {
                        if (await selectQuestion(selection.id, themeIndex, questionIndex)) {
                            panel.remove();
                            return;
                        }
                        status.textContent = "Выбор сейчас недоступен.";
                    } catch {
                        status.textContent = "Нет связи с игрой. Попробуйте ещё раз.";
                    }
                    buttons.forEach(item => { item.disabled = false; });
                });
                buttons.push(button);
                cell.append(button);
            });
        });

        panel.append(title, table, status);
        document.body.append(panel);
    },

    clear() {
        document.getElementById("hostless-question-selection")?.remove();
    }
};

globalThis.siHostlessPointInput = {
    receive(payload, submitPoint) {
        this.clear();
        const input = JSON.parse(payload);
        if (!input) {
            return;
        }

        const panel = document.createElement("section");
        panel.id = "hostless-point-input";
        const title = document.createElement("h2");
        title.textContent = input.caption || "Укажите точку на картинке";
        const status = document.createElement("p");
        status.setAttribute("role", "status");
        status.textContent = "Отметьте точку и подтвердите выбор.";
        const viewport = document.createElement("div");
        viewport.className = "point-image-viewport";
        const frame = document.createElement("div");
        frame.className = "point-image-frame";
        const image = document.createElement("img");
        image.alt = "Картинка для выбора точки";
        image.draggable = false;
        image.src = input.image;
        const marker = document.createElement("span");
        marker.className = "point-image-marker";
        marker.hidden = true;
        const controls = document.createElement("div");
        controls.className = "point-image-controls";
        const zoomOut = document.createElement("button");
        zoomOut.type = "button";
        zoomOut.textContent = "−";
        zoomOut.setAttribute("aria-label", "Уменьшить");
        const zoomIn = document.createElement("button");
        zoomIn.type = "button";
        zoomIn.textContent = "+";
        zoomIn.setAttribute("aria-label", "Увеличить");
        const confirm = document.createElement("button");
        confirm.type = "button";
        confirm.textContent = "Подтвердить точку";
        confirm.disabled = true;

        let zoom = 1;
        let selectedPoint;
        let submitting = false;
        function setZoom(nextZoom) {
            const centerX = (viewport.scrollLeft + Math.min(viewport.clientWidth, frame.offsetWidth) / 2) / frame.offsetWidth;
            const centerY = (viewport.scrollTop + Math.min(viewport.clientHeight, frame.offsetHeight) / 2) / frame.offsetHeight;
            zoom = nextZoom;
            frame.style.width = `${zoom * 100}%`;
            viewport.scrollLeft = centerX * frame.offsetWidth - viewport.clientWidth / 2;
            viewport.scrollTop = centerY * frame.offsetHeight - viewport.clientHeight / 2;
            zoomOut.disabled = zoom <= 1;
            zoomIn.disabled = zoom >= 4;
        }

        zoomOut.disabled = true;
        zoomOut.addEventListener("click", () => setZoom(Math.max(1, zoom / Math.SQRT2)));
        zoomIn.addEventListener("click", () => setZoom(Math.min(4, zoom * Math.SQRT2)));
        image.addEventListener("error", () => { status.textContent = "Картинка не загрузилась."; });
        image.addEventListener("click", event => {
            if (!image.naturalWidth || submitting) {
                return;
            }

            const rect = image.getBoundingClientRect();
            selectedPoint = {
                x: (event.clientX - rect.left) / rect.width,
                y: (event.clientY - rect.top) / rect.height
            };
            marker.style.left = `${selectedPoint.x * 100}%`;
            marker.style.top = `${selectedPoint.y * 100}%`;
            marker.hidden = false;
            confirm.disabled = false;
        });
        confirm.addEventListener("click", async () => {
            if (!selectedPoint) {
                return;
            }

            confirm.disabled = true;
            submitting = true;
            status.textContent = "Отправляем точку…";
            try {
                if (await submitPoint(input.id, selectedPoint.x, selectedPoint.y)) {
                    panel.remove();
                    return;
                }
                status.textContent = "Выбор сейчас недоступен.";
            } catch {
                status.textContent = "Нет связи с игрой. Попробуйте ещё раз.";
            }
            submitting = false;
            confirm.disabled = false;
        });

        frame.append(image, marker);
        viewport.append(frame);
        controls.append(zoomOut, zoomIn, confirm);
        panel.append(title, status, controls, viewport);
        document.body.append(panel);
    },

    clear() {
        document.getElementById("hostless-point-input")?.remove();
    }
};

try {
    sigame.run('reactHost');
} catch (e) {
    console.error(e);
}
