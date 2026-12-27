// DigiBallot - dependent drop-downs on the registration page: Province -> City -> NA and PA constituency.
// Data comes from /Account/Cities and /Account/Constituencies (JSON: [{ id, name, group }]).
(function () {
    'use strict';

    const picker = document.getElementById('constituencyPicker');
    if (!picker) {
        return;
    }

    const province = document.getElementById('ProvinceId');
    const city = document.getElementById('CityId');
    const na = document.getElementById('NaConstituencyId');
    const pa = document.getElementById('PaConstituencyId');

    const citiesUrl = picker.dataset.citiesUrl;
    const constituenciesUrl = picker.dataset.constituenciesUrl;

    function reset(select, placeholder) {
        select.innerHTML = '';
        const option = document.createElement('option');
        option.value = '';
        option.textContent = placeholder;
        select.appendChild(option);
        select.disabled = true;
    }

    function fill(select, items, placeholder, selected) {
        reset(select, placeholder);
        items.forEach(function (item) {
            const option = document.createElement('option');
            option.value = item.id;
            option.textContent = item.name;
            if (selected && String(item.id) === String(selected)) {
                option.selected = true;
            }
            select.appendChild(option);
        });
        select.disabled = items.length === 0;
        if (items.length === 0) {
            select.options[0].textContent = 'None available';
        }
    }

    function getJson(url) {
        return fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('Request failed');
                }
                return response.json();
            });
    }

    function loadConstituencies(cityId, selectedNa, selectedPa) {
        reset(na, 'Loading…');
        reset(pa, 'Loading…');
        if (!cityId) {
            reset(na, 'Select city first');
            reset(pa, 'Select city first');
            return Promise.resolve();
        }

        const naUrl = constituenciesUrl + '?cityId=' + encodeURIComponent(cityId) + '&type=NA';
        const paUrl = constituenciesUrl + '?cityId=' + encodeURIComponent(cityId) + '&type=PA';
        return Promise.all([getJson(naUrl), getJson(paUrl)])
            .then(function (results) {
                fill(na, results[0], 'Select NA constituency…', selectedNa);
                fill(pa, results[1], 'Select PA constituency…', selectedPa);
            })
            .catch(function () {
                reset(na, 'Could not load - reload the page');
                reset(pa, 'Could not load - reload the page');
            });
    }

    function loadCities(provinceId, selectedCity) {
        reset(city, 'Loading…');
        reset(na, 'Select city first');
        reset(pa, 'Select city first');
        if (!provinceId) {
            reset(city, 'Select province first');
            return Promise.resolve();
        }

        return getJson(citiesUrl + '?provinceId=' + encodeURIComponent(provinceId))
            .then(function (items) { fill(city, items, 'Select city…', selectedCity); })
            .catch(function () { reset(city, 'Could not load - reload the page'); });
    }

    province.addEventListener('change', function () { loadCities(province.value, null); });
    city.addEventListener('change', function () { loadConstituencies(city.value, null, null); });

    // After a failed submit the server re-renders the form: restore the previous choices.
    if (province.value) {
        loadCities(province.value, picker.dataset.selectedCity).then(function () {
            if (city.value) {
                return loadConstituencies(city.value, picker.dataset.selectedNa, picker.dataset.selectedPa);
            }
            return undefined;
        });
    }
})();
