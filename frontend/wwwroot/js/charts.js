// DigiBallot - Chart.js helpers.
// Every <canvas data-chart-url="..." data-chart-type="bar|doughnut|pie|line"> on the page is filled from a JSON
// endpoint that returns { labels: [...], datasets: [{ label: "...", data: [...] }] }.
// Optional attributes: data-chart-horizontal="true" (horizontal bars), data-chart-percent="true" (0-100 % axis).
(function () {
    'use strict';

    const palette = ['#0b6e4f', '#f4b740', '#1f6feb', '#c2403a', '#0e8fa8', '#8a5cd1', '#5b6b75', '#e07a2f', '#2fa36b', '#d6457f'];

    function showMessage(canvas, text) {
        const box = canvas.parentElement;
        canvas.style.display = 'none';
        const message = document.createElement('div');
        message.className = 'db-chart-message';
        message.textContent = text;
        box.appendChild(message);
    }

    function build(canvas, data) {
        const type = canvas.dataset.chartType || 'bar';
        const horizontal = canvas.dataset.chartHorizontal === 'true';
        const percent = canvas.dataset.chartPercent === 'true';
        const round = type === 'doughnut' || type === 'pie';
        const total = (data.datasets || []).reduce(function (sum, d) {
            return sum + (d.data || []).reduce(function (a, b) { return a + Number(b); }, 0);
        }, 0);

        if (!data.labels || data.labels.length === 0) {
            showMessage(canvas, 'No data to show yet.');
            return;
        }

        if (round && total === 0) {
            showMessage(canvas, 'Nothing to show yet: all values are zero.');
            return;
        }

        const datasets = data.datasets.map(function (d, i) {
            const colors = round || data.datasets.length === 1
                ? data.labels.map(function (_, j) { return palette[j % palette.length]; })
                : palette[i % palette.length];
            return {
                label: d.label,
                data: d.data,
                backgroundColor: round || data.datasets.length > 1 ? colors : palette[0],
                borderColor: round ? '#ffffff' : 'transparent',
                borderWidth: round ? 2 : 0,
                borderRadius: round ? 0 : 6,
                maxBarThickness: 48
            };
        });

        const valueAxis = {
            beginAtZero: true,
            grid: { color: '#eef1f0' },
            ticks: {
                precision: percent ? undefined : 0,
                callback: function (value) { return percent ? value + '%' : value; }
            }
        };
        if (percent) {
            valueAxis.max = 100;
        }

        const options = {
            responsive: true,
            maintainAspectRatio: false,
            indexAxis: horizontal ? 'y' : 'x',
            plugins: {
                legend: { display: round || data.datasets.length > 1, position: 'bottom', labels: { usePointStyle: true, boxWidth: 8 } },
                tooltip: {
                    callbacks: {
                        label: function (context) {
                            const raw = context.parsed && typeof context.parsed === 'object'
                                ? (horizontal ? context.parsed.x : context.parsed.y)
                                : context.parsed;
                            const name = context.dataset.label ? context.dataset.label + ': ' : '';
                            if (percent) {
                                return name + Number(raw).toFixed(2) + '%';
                            }
                            if (round && total > 0) {
                                return context.label + ': ' + raw + ' (' + (100 * raw / total).toFixed(1) + '%)';
                            }
                            return name + Number(raw).toLocaleString();
                        }
                    }
                }
            }
        };

        if (!round) {
            options.scales = horizontal
                ? { x: valueAxis, y: { grid: { display: false } } }
                : { y: valueAxis, x: { grid: { display: false } } };
        }

        // eslint-disable-next-line no-new
        new window.Chart(canvas, { type: type, data: { labels: data.labels, datasets: datasets }, options: options });
    }

    function load(canvas) {
        const url = canvas.dataset.chartUrl;
        fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (response) {
                return response.json().then(function (body) {
                    if (!response.ok) {
                        throw new Error(body && body.error ? body.error : 'Could not load chart data.');
                    }
                    return body;
                });
            })
            .then(function (data) { build(canvas, data); })
            .catch(function (error) { showMessage(canvas, error.message || 'Could not load chart data.'); });
    }

    document.addEventListener('DOMContentLoaded', function () {
        if (!window.Chart) {
            document.querySelectorAll('canvas[data-chart-url]').forEach(function (canvas) {
                showMessage(canvas, 'Chart.js is missing. Run tools\\get-libs.ps1 (see README).');
            });
            return;
        }

        window.Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
        window.Chart.defaults.color = '#4b5b56';
        document.querySelectorAll('canvas[data-chart-url]').forEach(load);
    });
})();
