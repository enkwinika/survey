// Auth utilities
const Auth = {
    isAuthenticated: () => {
        // This is a client-side check, actual security is on the server
        return !!localStorage.getItem('username');
    },
    logout: () => {
        localStorage.clear();
        window.location.href = '/home/index';
    }
};
