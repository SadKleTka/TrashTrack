// Вход и регистрация сотрудников Тазалыка. Глобальный объект TTAuth.
const TTAuth = (() => {
    // Куда вернуться после входа: ?return=/Map/Home/Index (только свои страницы)
    function returnUrl() {
        const value = new URLSearchParams(location.search).get('return');
        return value && value.startsWith('/') && !value.startsWith('//') ? value : '/Map/Home/Index';
    }

    function showError(el, message) {
        el.textContent = message;
        el.hidden = !message;
    }

    async function login(loginValue, password) {
        const data = await TT.api('/api/Auth/login', { method: 'POST', json: { login: loginValue, password } });
        if (!data.state) throw new Error(data.message);
        TT.setToken(data.message);
        location.href = returnUrl();
    }

    function initLogin(formId, errorId) {
        const form = document.getElementById(formId);
        const error = document.getElementById(errorId);
        form.addEventListener('submit', async e => {
            e.preventDefault();
            showError(error, '');
            const button = form.querySelector('button[type=submit]');
            button.disabled = true;
            try {
                await login(form.login.value.trim(), form.password.value);
            } catch (ex) {
                showError(error, ex.message);
            } finally {
                button.disabled = false;
            }
        });
    }

    function initRegister(formId, errorId) {
        const form = document.getElementById(formId);
        const error = document.getElementById(errorId);
        form.addEventListener('submit', async e => {
            e.preventDefault();
            showError(error, '');
            const button = form.querySelector('button[type=submit]');
            button.disabled = true;
            try {
                const body = {
                    fullName: form.fullName.value.trim(),
                    username: form.username.value.trim(),
                    email: form.email.value.trim(),
                    password: form.password.value,
                    role: form.role.value,
                    employeeCode: form.employeeCode.value.trim(),
                };
                const data = await TT.api('/api/Auth/register', { method: 'POST', json: body });
                if (!data.state) throw new Error(data.message);
                // Сразу входим, чтобы не вводить пароль второй раз
                await login(body.username, body.password);
            } catch (ex) {
                showError(error, ex.message);
            } finally {
                button.disabled = false;
            }
        });
    }

    return { initLogin, initRegister };
})();
