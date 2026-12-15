document.addEventListener("DOMContentLoaded", function () {
    console.log("CareCurator Loaded");
    initNavbar();
});

/* NAVIGATION */
function navigateTo(target, id = null) {
    const routes = {
        'homepage':           '/Home/Index',
        'service-list':       '/Service/Index',
        'booking':            '/Booking/Index',
        'login':              '/Account/Index',
        'register':           '/Account/Register',
        'aboutUs':            '/AboutUs',
        'contact':            '/Contact',
        'blog':               '/Blog',
        'recruitment':        '/Home/Recruitment',
        'admin-dashboard':    '/Admin/Dashboard',
        'employee-dashboard': '/Employee/Dashboard',
        'customer-dashboard': '/Home/Index',
    };

    if (target === 'service-detail') {
        window.location.href = id ? `/Service/Detail/${id}` : '/Service/Detail/1';
        return;
    }

    if (target === 'apply-recruitment') {
        window.location.href = id ? `/Home/ApplyRecruitment?jobId=${id}` : '/Home/ApplyRecruitment';
        return;
    }

    if (routes[target]) {
        window.location.href = routes[target];
    } else {
        console.warn('Navigation target not found:', target);
    }
}

/* NAVBAR — scroll shadow */
function initNavbar() {
    const header = document.querySelector("#global-header");
    if (!header) return;
    window.addEventListener("scroll", function () {
        header.classList.toggle("shadow-lg", window.scrollY > 50);
    });
}
