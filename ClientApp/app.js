const API_URL = 'http://localhost:5000/api';

class AuthService {
    constructor() {
        this.token = localStorage.getItem('jwtToken');
        this.refreshToken = this.getRefreshTokenFromCookie();
        this.setupTokenRefresh();
    }

    getRefreshTokenFromCookie() {
        const cookies = document.cookie.split(';');
        for (let cookie of cookies) {
            const [name, value] = cookie.trim().split('=');
            if (name === 'refreshToken') {
                return value;
            }
        }
        return null;
    }

    async request(url, options = {}) {
        const config = {
            ...options,
            headers: {
                'Content-Type': 'application/json',
                ...options.headers
            },
            credentials: 'include' // Важно для cookies
        };

        if (this.token) {
            config.headers['Authorization'] = `Bearer ${this.token}`;
        }

        try {
            const response = await fetch(`${API_URL}${url}`, config);
            
            // Если токен истек, пытаемся обновить
            if (response.status === 401 && this.refreshToken) {
                const refreshed = await this.refreshTokenRequest();
                if (refreshed) {
                    // Повторяем запрос с новым токеном
                    config.headers['Authorization'] = `Bearer ${this.token}`;
                    return await fetch(`${API_URL}${url}`, config);
                }
            }

            return response;
        } catch (error) {
            console.error('Request error:', error);
            throw error;
        }
    }

    async refreshTokenRequest() {
        try {
            const response = await fetch(`${API_URL}/account/refresh-token`, {
                method: 'POST',
                credentials: 'include',
                headers: {
                    'Content-Type': 'application/json'
                }
            });

            if (response.ok) {
                const data = await response.json();
                this.token = data.jwtToken;
                localStorage.setItem('jwtToken', this.token);
                this.refreshToken = data.refreshToken;
                return true;
            }
            
            return false;
        } catch (error) {
            console.error('Token refresh error:', error);
            this.logout();
            return false;
        }
    }

    setupTokenRefresh() {
        // Проверяем токен каждые 10 минут
        setInterval(() => {
            if (this.token && this.refreshToken) {
                this.refreshTokenRequest();
            }
        }, 10 * 60 * 1000);
    }

    async login(email, password) {
        const response = await fetch(`${API_URL}/account/authenticate`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            credentials: 'include',
            body: JSON.stringify({ email, password })
        });

        const data = await response.json();

        if (response.ok) {
            this.token = data.jwtToken;
            localStorage.setItem('jwtToken', this.token);
            this.refreshToken = data.refreshToken;
            return data;
        }

        throw new Error(data.message || 'Ошибка входа');
    }

    async register(userData) {
        const response = await fetch(`${API_URL}/account/register`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            credentials: 'include',
            body: JSON.stringify(userData)
        });

        const data = await response.json();

        if (response.ok) {
            this.token = data.jwtToken;
            localStorage.setItem('jwtToken', this.token);
            this.refreshToken = data.refreshToken;
            return data;
        }

        throw new Error(data.message || 'Ошибка регистрации');
    }

    async getUserInfo() {
        const response = await this.request('/account');
        const data = await response.json();
        
        if (response.ok) {
            return data;
        }
        
        throw new Error(data.message || 'Ошибка получения информации');
    }

    logout() {
        this.token = null;
        this.refreshToken = null;
        localStorage.removeItem('jwtToken');
        document.cookie = 'refreshToken=; expires=Thu, 01 Jan 1970 00:00:00 UTC; path=/;';
    }

    isAuthenticated() {
        return !!this.token;
    }
}

const authService = new AuthService();

// DOM элементы
const loginSection = document.getElementById('auth-section');
const registerSection = document.getElementById('register-section');
const mainSection = document.getElementById('main-section');
const loginForm = document.getElementById('login-form');
const registerForm = document.getElementById('register-form');
const showRegisterLink = document.getElementById('show-register');
const showLoginLink = document.getElementById('show-login');
const logoutBtn = document.getElementById('logout-btn');
const authError = document.getElementById('auth-error');
const registerError = document.getElementById('register-error');
const registerSuccess = document.getElementById('register-success');

// Переключение между формами
showRegisterLink?.addEventListener('click', (e) => {
    e.preventDefault();
    loginSection.style.display = 'none';
    registerSection.style.display = 'block';
    authError.classList.remove('show');
});

showLoginLink?.addEventListener('click', (e) => {
    e.preventDefault();
    registerSection.style.display = 'none';
    loginSection.style.display = 'block';
    registerError.classList.remove('show');
    registerSuccess.classList.remove('show');
});

// Форма входа
loginForm?.addEventListener('submit', async (e) => {
    e.preventDefault();
    authError.classList.remove('show');

    const email = document.getElementById('login-email').value;
    const password = document.getElementById('login-password').value;

    try {
        await authService.login(email, password);
        await showMainSection();
    } catch (error) {
        authError.textContent = error.message;
        authError.classList.add('show');
    }
});

// Форма регистрации
registerForm?.addEventListener('submit', async (e) => {
    e.preventDefault();
    registerError.classList.remove('show');
    registerSuccess.classList.remove('show');

    const password = document.getElementById('register-password').value;
    const confirmPassword = document.getElementById('register-confirm-password').value;

    if (password !== confirmPassword) {
        registerError.textContent = 'Пароли не совпадают';
        registerError.classList.add('show');
        return;
    }

    const userData = {
        login: document.getElementById('register-login').value,
        firstName: document.getElementById('register-firstname').value,
        lastName: document.getElementById('register-lastname').value,
        title: document.getElementById('register-title').value,
        email: document.getElementById('register-email').value,
        password: password,
        confirmPassword: confirmPassword,
        acceptTerms: document.getElementById('register-accept-terms').checked
    };

    try {
        await authService.register(userData);
        registerSuccess.textContent = 'Регистрация успешна! На ваш email отправлено письмо для подтверждения. Вы можете войти в систему.';
        registerSuccess.classList.add('show');
        
        // Переключаемся на форму входа через 3 секунды
        setTimeout(() => {
            registerSection.style.display = 'none';
            loginSection.style.display = 'block';
            registerSuccess.classList.remove('show');
        }, 3000);
    } catch (error) {
        registerError.textContent = error.message;
        registerError.classList.add('show');
    }
});

// Выход
logoutBtn?.addEventListener('click', () => {
    authService.logout();
    mainSection.style.display = 'none';
    loginSection.style.display = 'block';
});

// Показать главную секцию
async function showMainSection() {
    try {
        const userInfo = await authService.getUserInfo();
        const userDetails = document.getElementById('user-details');
        
        userDetails.innerHTML = `
            <p><strong>ID:</strong> ${userInfo.id}</p>
            <p><strong>Имя:</strong> ${userInfo.firstName} ${userInfo.lastName}</p>
            <p><strong>Email:</strong> ${userInfo.email}</p>
            <p><strong>Роль:</strong> ${userInfo.role}</p>
            <p><strong>Email подтвержден:</strong> ${userInfo.isVerified ? 'Да' : 'Нет'}</p>
            <p><strong>Дата регистрации:</strong> ${new Date(userInfo.created).toLocaleString('ru-RU')}</p>
        `;

        loginSection.style.display = 'none';
        registerSection.style.display = 'none';
        mainSection.style.display = 'block';
    } catch (error) {
        console.error('Error loading user info:', error);
        authService.logout();
    }
}

// Проверка аутентификации при загрузке
if (authService.isAuthenticated()) {
    showMainSection();
}
