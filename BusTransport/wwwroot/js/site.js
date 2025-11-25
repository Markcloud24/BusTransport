// ============ GLOBAL BACK BUTTON SYSTEM ============

// Define page navigation mapping
const navigationMap = {
    '/Trips': '/Passenger/Dashboard',
    '/Bookings/SelectSeat': '/Trips',
    '/Bookings/Payment': '/Bookings/SelectSeat',
    '/Bookings/MyBookings': '/Passenger/Dashboard',
    '/Admin/ManageTrips': '/Admin/Dashboard',
    '/Admin/CreateTrip': '/Admin/ManageTrips',
    '/Admin/EditTrip': '/Admin/ManageTrips',
    '/Admin/ViewBookings': '/Admin/Dashboard',
    '/Admin/FinancialReports': '/Admin/Dashboard',
    '/Passenger/Dashboard': null, // No back button needed
    '/Admin/Dashboard': null, // No back button needed
    '/': null // No back button on home
};

// Initialize back button on page load
document.addEventListener('DOMContentLoaded', function () {
    initializeBackButton();
    setupPasswordToggle();
});

function initializeBackButton() {
    const currentPath = window.location.pathname;
    const backButtonContainer = document.getElementById('backButtonContainer');
    const globalBackButton = document.getElementById('globalBackButton');

    // Determine if current page should have a back button
    let shouldShowBackButton = false;
    let backPath = null;

    // Check if path exists in navigation map
    for (let path in navigationMap) {
        if (currentPath.toLowerCase().includes(path.toLowerCase())) {
            if (navigationMap[path] !== null) {
                shouldShowBackButton = true;
                backPath = navigationMap[path];
            }
            break;
        }
    }

    // Show or hide back button
    if (shouldShowBackButton && backButtonContainer) {
        backButtonContainer.style.display = 'flex';

        // Store back path in button for use in goBack function
        if (globalBackButton) {
            globalBackButton.setAttribute('data-back-path', backPath);
        }
    } else if (backButtonContainer) {
        backButtonContainer.style.display = 'none';
    }
}

function goBack() {
    const backButton = document.getElementById('globalBackButton');
    const backPath = backButton.getAttribute('data-back-path');

    if (backPath) {
        // Navigate to specified path
        window.location.href = backPath;
    } else {
        // Fallback to browser back
        window.history.back();
    }
}

// Password toggle functionality (existing)
function setupPasswordToggle() {
    const togglePassword = document.querySelector('#togglePassword');
    const password = document.querySelector('#Password');
    const eyeIcon = document.querySelector('#eyeIcon');

    if (togglePassword && password && eyeIcon) {
        togglePassword.addEventListener('click', function () {
            const type = password.getAttribute('type') === 'password' ? 'text' : 'password';
            password.setAttribute('type', type);
            eyeIcon.classList.toggle('fa-eye');
            eyeIcon.classList.toggle('fa-eye-slash');
        });
    }
}

// Alternative: Revenue alert
function showRevenueAlert(amount) {
    alert(`Total revenue so far: ₱${amount}`);
}