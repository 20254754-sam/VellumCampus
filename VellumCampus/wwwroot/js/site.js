// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
(function () {
    function initializeThemeToggle() {
        var root = document.documentElement;
        var toggle = document.getElementById('themeToggle');
        if (!toggle) {
            return;
        }

        function isDarkTheme() {
            return root.classList.contains('theme-dark');
        }

        function syncThemeButton() {
            var darkThemeEnabled = isDarkTheme();
            toggle.setAttribute('aria-pressed', darkThemeEnabled ? 'true' : 'false');
            toggle.setAttribute('aria-label', darkThemeEnabled ? 'Switch to light theme' : 'Switch to dark theme');
            toggle.setAttribute('title', darkThemeEnabled ? 'Light theme' : 'Dark theme');
        }

        function applyTheme(theme) {
            root.classList.toggle('theme-dark', theme === 'dark');
            try {
                localStorage.setItem('vellumcampus:theme', theme);
            } catch (error) {
            }
            syncThemeButton();
        }

        toggle.addEventListener('click', function () {
            applyTheme(isDarkTheme() ? 'light' : 'dark');
        });

        syncThemeButton();
    }

    function initializeStudentSearchPickers() {
        document.querySelectorAll('[data-student-search-root]').forEach(function (root) {
            const input = root.querySelector('[data-student-search-input]');
            const hidden = root.querySelector('[data-student-search-value]');
            const status = root.querySelector('[data-student-search-status]');
            const options = Array.from(root.querySelectorAll('[data-student-option]'));
            if (!input || !hidden || !status) {
                return;
            }

            function visibleOptions() {
                return options.filter(function (option) {
                    return option.style.display !== 'none';
                });
            }

            function filterOptions() {
                const query = input.value.trim().toLowerCase();
                hidden.value = '';

                options.forEach(function (option) {
                    const haystack = (option.getAttribute('data-student-search-text') || '').toLowerCase();
                    option.style.display = !query || haystack.includes(query) ? '' : 'none';
                });

                const count = visibleOptions().length;
                if (!query) {
                    status.textContent = options.length === 0
                        ? 'No available students to add.'
                        : 'Search by student number or name, then choose one result.';
                } else if (count === 0) {
                    status.textContent = 'No matching students found.';
                } else {
                    status.textContent = count + ' matching student(s). Click one result to select.';
                }
            }

            input.addEventListener('input', filterOptions);

            options.forEach(function (option) {
                option.addEventListener('click', function () {
                    hidden.value = option.getAttribute('data-student-id') || '';
                    input.value = option.getAttribute('data-student-label') || '';
                    status.textContent = 'Selected: ' + input.value;
                    options.forEach(function (item) {
                        item.style.display = '';
                    });
                });
            });

            filterOptions();
        });
    }

    function getCheckboxes(container) {
        return Array.from(container.querySelectorAll('input[type="checkbox"][name="studentIds"]'));
    }

    function updateSelectedCount(container) {
        const form = container.closest('form');
        const counter = form ? form.querySelector('[data-selected-count]') : null;
        if (!counter) {
            return;
        }

        const checkedCount = getCheckboxes(container).filter(function (checkbox) {
            return checkbox.checked;
        }).length;

        counter.textContent = String(checkedCount);
    }

    function initializeAttendanceSelectors() {
        document.querySelectorAll('[data-student-selector]').forEach(function (container) {
            updateSelectedCount(container);
        });
    }

    function initializeSubjectFilters() {
        document.querySelectorAll('[data-subject-filter-input]').forEach(function (input) {
            input.addEventListener('input', function () {
                var query = input.value.trim().toLowerCase();
                document.querySelectorAll('[data-subject-card]').forEach(function (card) {
                    var text = (card.getAttribute('data-subject-search-text') || '').toLowerCase();
                    card.style.display = !query || text.includes(query) ? '' : 'none';
                });
            });
        });
    }

    function initializeInteractiveControls() {
        initializeThemeToggle();
        initializeAttendanceSelectors();
        initializeStudentSearchPickers();
        initializeSubjectFilters();
    }

    document.addEventListener('click', function (event) {
        const trigger = event.target.closest('[data-select-students]');
        if (!trigger) {
            return;
        }

        const form = trigger.closest('form');
        const selector = form ? form.querySelector('[data-student-selector]') : null;
        if (!selector) {
            return;
        }

        event.preventDefault();

        const shouldSelect = trigger.getAttribute('data-select-students') === 'all';
        getCheckboxes(selector).forEach(function (checkbox) {
            checkbox.checked = shouldSelect;
        });

        updateSelectedCount(selector);
    });

    document.addEventListener('change', function (event) {
        const checkbox = event.target.closest('input[type="checkbox"][name="studentIds"]');
        if (!checkbox) {
            return;
        }

        const selector = checkbox.closest('[data-student-selector]');
        if (selector) {
            updateSelectedCount(selector);
        }
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initializeInteractiveControls);
    } else {
        initializeInteractiveControls();
    }
})();
