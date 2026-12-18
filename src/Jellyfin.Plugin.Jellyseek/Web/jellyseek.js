/* Jellyseek web UI: the dashboard page and the optional header button share this script. */
(function () {
    'use strict';

    if (window.Jellyseek && window.Jellyseek.loaded) {
        return;
    }

    var ICON = '<svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false">'
        + '<path fill="currentColor" d="M20 2H8a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2zm-2 5h-3v5.5a2.5 2.5 0 1 1-2.5-2.5c.57 0 1.08.19 1.5.51V5h4v2zM4 6H2v14a2 2 0 0 0 2 2h14v-2H4V6z"/>'
        + '</svg>';

    var CSS = [
        '.jsk{--jsk-accent:#00a4dc;--jsk-line:rgba(128,128,128,.28);--jsk-soft:rgba(128,128,128,.12);font-size:15px;line-height:1.45;max-width:1100px;margin:0 auto;padding:4px 0 40px}',
        '.jsk *{box-sizing:border-box}',
        '.jsk h2{font-size:1.6em;font-weight:500;margin:.2em 0 .1em}',
        '.jsk h3{font-size:1.15em;font-weight:500;margin:1.6em 0 .6em}',
        '.jsk .jsk-sub{opacity:.7;margin:0 0 1.2em}',
        '.jsk .jsk-row{display:flex;gap:10px;align-items:center;flex-wrap:wrap}',
        '.jsk input[type=text],.jsk input[type=password],.jsk input[type=number],.jsk select{font:inherit;color:inherit;background:var(--jsk-soft);border:1px solid var(--jsk-line);border-radius:6px;padding:.6em .8em;min-width:0}',
        '.jsk input:focus,.jsk select:focus{outline:2px solid var(--jsk-accent);outline-offset:-1px}',
        '.jsk select option{color:#000}',
        '.jsk .jsk-search input{flex:1 1 260px;font-size:1.05em}',
        '.jsk button{font:inherit;color:inherit;background:var(--jsk-soft);border:1px solid var(--jsk-line);border-radius:6px;padding:.55em 1em;cursor:pointer;white-space:nowrap}',
        '.jsk button:hover:not(:disabled){border-color:var(--jsk-accent)}',
        '.jsk button:disabled{opacity:.55;cursor:default}',
        '.jsk button.jsk-primary{background:var(--jsk-accent);border-color:var(--jsk-accent);color:#fff}',
        '.jsk button.jsk-small{padding:.3em .75em;font-size:.9em}',
        '.jsk .jsk-status{margin:.8em 0;min-height:1.4em;opacity:.85}',
        '.jsk .jsk-error{color:#ff6b6b}',
        '.jsk .jsk-ok{color:#4cd07d}',
        '.jsk .jsk-banner{border:1px solid var(--jsk-line);border-left:4px solid #f0ad4e;border-radius:6px;padding:.8em 1em;margin:0 0 1em;background:var(--jsk-soft)}',
        '.jsk .jsk-list{display:flex;flex-direction:column;gap:8px}',
        '.jsk .jsk-card{border:1px solid var(--jsk-line);border-radius:8px;padding:.75em .9em;display:flex;gap:12px;align-items:flex-start;background:var(--jsk-soft)}',
        '.jsk .jsk-card .jsk-main{flex:1;min-width:0}',
        '.jsk .jsk-title{font-weight:600;word-break:break-word}',
        '.jsk .jsk-meta{opacity:.72;font-size:.9em;word-break:break-word}',
        '.jsk .jsk-tracks{opacity:.6;font-size:.85em;margin-top:.25em;word-break:break-word}',
        '.jsk .jsk-badges{display:flex;gap:6px;flex-wrap:wrap;margin-top:.4em}',
        '.jsk .jsk-badge{font-size:.78em;border-radius:999px;padding:.1em .6em;border:1px solid var(--jsk-line)}',
        '.jsk .jsk-badge.q4{background:#7b4dff33;border-color:#7b4dff}',
        '.jsk .jsk-badge.q3{background:#00a4dc33;border-color:#00a4dc}',
        '.jsk .jsk-badge.q2{background:#4cd07d26;border-color:#4cd07d}',
        '.jsk .jsk-badge.free{border-color:#4cd07d;color:#4cd07d}',
        '.jsk .jsk-badge.busy{border-color:#f0ad4e;color:#f0ad4e}',
        '.jsk .jsk-pill{font-size:.8em;border-radius:999px;padding:.1em .65em;border:1px solid var(--jsk-line);white-space:nowrap}',
        '.jsk .jsk-pill.Done{border-color:#4cd07d;color:#4cd07d}',
        '.jsk .jsk-pill.Failed{border-color:#ff6b6b;color:#ff6b6b}',
        '.jsk .jsk-pill.Downloading,.jsk .jsk-pill.Importing{border-color:var(--jsk-accent);color:var(--jsk-accent)}',
        '.jsk .jsk-bar{height:6px;border-radius:3px;background:var(--jsk-line);overflow:hidden;margin:.5em 0 .2em}',
        '.jsk .jsk-bar>div{height:100%;background:var(--jsk-accent);transition:width .4s}',
        '.jsk .jsk-actions{display:flex;gap:6px;flex-wrap:wrap;justify-content:flex-end}',
        '.jsk .jsk-empty{opacity:.6;padding:.5em 0}',
        '.jsk details{border:1px solid var(--jsk-line);border-radius:8px;padding:.6em .9em;margin-top:1.6em}',
        '.jsk summary{cursor:pointer;font-weight:500}',
        '.jsk .jsk-form{display:grid;grid-template-columns:minmax(160px,240px) 1fr;gap:10px 16px;align-items:center;margin-top:1em}',
        '.jsk .jsk-form label{opacity:.85}',
        '.jsk .jsk-form .jsk-help{grid-column:2;opacity:.6;font-size:.85em;margin-top:-6px}',
        '.jsk .jsk-form input[type=checkbox]{width:18px;height:18px;justify-self:start}',
        '.jsk .jsk-checks{margin:.8em 0 0;padding-left:1.2em}',
        '@media (max-width:640px){.jsk .jsk-form{grid-template-columns:1fr}.jsk .jsk-form .jsk-help{grid-column:1}.jsk .jsk-card{flex-direction:column}.jsk .jsk-actions{justify-content:flex-start}}',
        '.jsk-overlay{position:fixed;inset:0;z-index:99999;background:rgba(0,0,0,.6);display:flex;align-items:stretch;justify-content:center}',
        '.jsk-overlay>.jsk-panel{background:#181818;color:#eee;width:min(1100px,100%);overflow:auto;padding:16px 20px;position:relative;box-shadow:0 0 40px rgba(0,0,0,.6)}',
        '.jsk-overlay .jsk-close{position:sticky;top:0;float:right;font-size:1.4em;line-height:1;padding:.2em .5em;background:#2a2a2a;border:1px solid #444;border-radius:6px;color:#eee;cursor:pointer;z-index:1}',
        '.jsk-fab{position:fixed;right:18px;bottom:18px;z-index:9999;width:48px;height:48px;border-radius:50%;border:0;background:#00a4dc;color:#fff;display:flex;align-items:center;justify-content:center;cursor:pointer;box-shadow:0 2px 10px rgba(0,0,0,.5)}',
        '.jsk-headerbtn{display:inline-flex;align-items:center;justify-content:center;background:none;border:0;color:inherit;cursor:pointer;padding:.5em;border-radius:50%}',
        '.jsk-headerbtn:hover{background:rgba(128,128,128,.2)}'
    ].join('\n');

    // ---------- helpers ----------

    function injectStyle() {
        if (document.getElementById('jellyseek-style')) {
            return;
        }

        var style = document.createElement('style');
        style.id = 'jellyseek-style';
        style.textContent = CSS;
        document.head.appendChild(style);
    }

    function h(tag, attrs, children) {
        var el = document.createElement(tag);
        Object.keys(attrs || {}).forEach(function (key) {
            var value = attrs[key];
            if (value === null || value === undefined || value === false) {
                return;
            }

            if (key === 'class') {
                el.className = value;
            } else if (key === 'text') {
                el.textContent = value;
            } else if (key.indexOf('on') === 0) {
                el.addEventListener(key.substring(2), value);
            } else if (key === 'value' || key === 'checked' || key === 'disabled') {
                el[key] = value;
            } else {
                el.setAttribute(key, value === true ? '' : value);
            }
        });
        (children || []).forEach(function (child) {
            if (child === null || child === undefined || child === false) {
                return;
            }

            el.appendChild(typeof child === 'string' ? document.createTextNode(child) : child);
        });
        return el;
    }

    function basePath() {
        var path = window.location.pathname;
        var i = path.indexOf('/web/');
        return i >= 0 ? path.substring(0, i) : '';
    }

    function url(path) {
        var client = window.ApiClient;
        if (client && typeof client.getUrl === 'function') {
            return client.getUrl(path);
        }

        return window.location.origin + basePath() + '/' + path;
    }

    function token() {
        var client = window.ApiClient;
        try {
            if (client && typeof client.accessToken === 'function' && client.accessToken()) {
                return client.accessToken();
            }
        } catch (e) { /* fall through */ }

        try {
            var creds = JSON.parse(window.localStorage.getItem('jellyfin_credentials') || '{}');
            var servers = creds.Servers || [];
            for (var i = 0; i < servers.length; i++) {
                if (servers[i].AccessToken) {
                    return servers[i].AccessToken;
                }
            }
        } catch (e) { /* no stored credentials */ }

        return null;
    }

    function api(method, path, body) {
        var headers = { 'Content-Type': 'application/json' };
        var t = token();
        if (t) {
            headers.Authorization = 'MediaBrowser Token="' + t + '"';
        }

        return fetch(url(path), {
            method: method,
            headers: headers,
            body: body === undefined ? undefined : JSON.stringify(body)
        }).then(function (response) {
            return response.text().then(function (text) {
                var data = null;
                try {
                    data = text ? JSON.parse(text) : null;
                } catch (e) { /* not JSON */ }

                if (!response.ok) {
                    var error = new Error((data && data.error) || ('Request failed (' + response.status + ')'));
                    error.status = response.status;
                    throw error;
                }

                return data;
            });
        });
    }

    function size(bytes) {
        if (!bytes) {
            return '';
        }

        var units = ['B', 'KB', 'MB', 'GB', 'TB'];
        var i = 0;
        while (bytes >= 1024 && i < units.length - 1) {
            bytes /= 1024;
            i++;
        }

        return (i === 0 ? bytes : bytes.toFixed(bytes < 10 ? 1 : 0)) + ' ' + units[i];
    }

    function plural(n, word) {
        return n + ' ' + word + (n === 1 ? '' : 's');
    }

    function stateLabel(state) {
        return (state || '').replace('Completed, ', '').replace('Queued, Remotely', 'Queued').replace('Queued, Locally', 'Queued');
    }

    // ---------- the main view ----------

    function View(root, options) {
        this.root = root;
        this.options = options || {};
        this.status = null;
        this.search = null;
        this.searchTimer = null;
        this.requestsTimer = null;
        this.queued = {};
    }

    View.prototype.start = function () {
        var self = this;
        injectStyle();
        self.root.innerHTML = '';
        self.root.classList.add('jsk');

        self.input = h('input', { type: 'text', placeholder: 'Artist, album or song', 'aria-label': 'Search Soulseek' });
        self.searchButton = h('button', { type: 'submit', class: 'jsk-primary', text: 'Search' });
        self.statusLine = h('div', { class: 'jsk-status', role: 'status' });
        self.results = h('div', { class: 'jsk-list' });
        self.requests = h('div', { class: 'jsk-list' });
        self.banner = h('div');
        self.settingsHost = h('div');

        var form = h('form', {
            class: 'jsk-row jsk-search',
            onsubmit: function (e) {
                e.preventDefault();
                self.runSearch();
            }
        }, [self.input, self.searchButton]);

        self.root.appendChild(h('h2', { text: 'Jellyseek' }));
        self.root.appendChild(h('p', { class: 'jsk-sub', text: 'Search Soulseek, pick a result, and the whole album downloads into your library.' }));
        self.root.appendChild(self.banner);
        self.root.appendChild(form);
        self.root.appendChild(self.statusLine);
        self.root.appendChild(self.results);
        self.root.appendChild(h('h3', { text: 'Downloads' }));
        self.root.appendChild(self.requests);
        self.root.appendChild(self.settingsHost);

        api('GET', 'Jellyseek/Status').then(function (status) {
            self.status = status;
            if (!status.allowed) {
                self.banner.appendChild(h('div', { class: 'jsk-banner', text: 'Your account isn\'t allowed to use Jellyseek. Ask an administrator.' }));
                form.style.display = 'none';
                return;
            }

            if (!status.configured) {
                self.banner.appendChild(h('div', { class: 'jsk-banner', text: status.isAdmin
                    ? 'Jellyseek isn\'t set up yet. Open Settings below and fill in slskd and the two folders.'
                    : 'Jellyseek isn\'t set up yet. Ask an administrator to finish its settings.' }));
            }

            if (status.isAdmin && self.options.settings) {
                self.renderSettings(!status.configured);
            }

            self.refreshRequests();
            self.input.focus();
        }).catch(function (error) {
            self.banner.appendChild(h('div', { class: 'jsk-banner', text: 'Couldn\'t reach Jellyseek: ' + error.message }));
        });

        self.requestsTimer = window.setInterval(function () {
            if (!document.body.contains(self.root)) {
                self.stop();
                return;
            }

            self.refreshRequests();
        }, 3000);
    };

    View.prototype.stop = function () {
        window.clearInterval(this.requestsTimer);
        window.clearTimeout(this.searchTimer);
    };

    View.prototype.setStatus = function (text, kind) {
        this.statusLine.textContent = text || '';
        this.statusLine.className = 'jsk-status' + (kind ? ' jsk-' + kind : '');
    };

    View.prototype.runSearch = function () {
        var self = this;
        var query = self.input.value.trim();
        if (query.length < 2) {
            self.setStatus('Type an artist, album or song.', 'error');
            return;
        }

        window.clearTimeout(self.searchTimer);
        self.results.innerHTML = '';
        self.searchButton.disabled = true;
        self.setStatus('Searching Soulseek\u2026');
        api('POST', 'Jellyseek/Search', { query: query }).then(function (data) {
            self.search = data.id;
            self.pollSearch(data.id, Date.now());
        }).catch(function (error) {
            self.searchButton.disabled = false;
            self.setStatus(error.message, 'error');
        });
    };

    View.prototype.pollSearch = function (id, started) {
        var self = this;
        if (self.search !== id) {
            return;
        }

        api('GET', 'Jellyseek/Search/' + id).then(function (data) {
            if (self.search !== id) {
                return;
            }

            if (!data.complete) {
                var seconds = Math.round((Date.now() - started) / 1000);
                self.setStatus('Searching Soulseek\u2026 ' + seconds + 's' + (data.responseCount ? ', ' + plural(data.responseCount, 'user') + ' answered' : ''));
                self.searchTimer = window.setTimeout(function () { self.pollSearch(id, started); }, 1500);
                return;
            }

            self.searchButton.disabled = false;
            if (data.error) {
                self.setStatus(data.error, 'error');
                return;
            }

            self.setStatus(data.results.length
                ? plural(data.results.length, 'folder') + ' found for \u201c' + data.query + '\u201d. Best quality and fastest first.'
                : 'Nothing found for \u201c' + data.query + '\u201d. Try fewer words, or just the artist and album.');
            self.renderResults(id, data.results);
        }).catch(function (error) {
            self.searchButton.disabled = false;
            self.setStatus(error.message, 'error');
        });
    };

    View.prototype.renderResults = function (searchId, results) {
        var self = this;
        self.results.innerHTML = '';
        results.forEach(function (r) {
            var key = r.username + '\n' + r.directory;
            var button = h('button', { class: 'jsk-primary', text: self.queued[key] ? 'Queued' : 'Download album', disabled: !!self.queued[key] });
            button.addEventListener('click', function () {
                button.disabled = true;
                button.textContent = 'Queuing\u2026';
                api('POST', 'Jellyseek/Download', { searchId: searchId, resultId: r.id }).then(function () {
                    self.queued[key] = true;
                    button.textContent = 'Queued';
                    self.refreshRequests();
                }).catch(function (error) {
                    button.disabled = false;
                    button.textContent = 'Download album';
                    self.setStatus(error.message, 'error');
                });
            });

            var matched = r.matchedCount === 1
                ? '1 matching track: ' + r.matchedNames[0]
                : plural(r.matchedCount, 'matching track') + (r.matchedSize ? ' \u00b7 ' + size(r.matchedSize) : '');
            var badges = [h('span', { class: 'jsk-badge q' + r.tier, text: r.quality || 'Unknown' })];
            badges.push(r.freeSlot
                ? h('span', { class: 'jsk-badge free', text: 'Free slot' })
                : h('span', { class: 'jsk-badge busy', text: 'Queue: ' + r.queueLength }));
            if (r.uploadSpeed) {
                badges.push(h('span', { class: 'jsk-badge', text: size(r.uploadSpeed) + '/s' }));
            }

            self.results.appendChild(h('div', { class: 'jsk-card' }, [
                h('div', { class: 'jsk-main' }, [
                    h('div', { class: 'jsk-title', text: r.folderName }),
                    h('div', { class: 'jsk-meta', text: (r.parentName ? r.parentName + ' \u00b7 ' : '') + 'from ' + r.username }),
                    h('div', { class: 'jsk-tracks', text: matched }),
                    h('div', { class: 'jsk-badges' }, badges)
                ]),
                h('div', { class: 'jsk-actions' }, [button])
            ]));
        });
    };

    View.prototype.refreshRequests = function () {
        var self = this;
        if (!self.status || !self.status.allowed) {
            return;
        }

        api('GET', 'Jellyseek/Requests').then(function (list) {
            self.renderRequests(list || []);
        }).catch(function () { /* try again on the next tick */ });
    };

    View.prototype.renderRequests = function (list) {
        var self = this;
        var openActions = self.requests.querySelector('button:focus');
        if (openActions) {
            return; // don't redraw under the user's pointer/keyboard
        }

        self.requests.innerHTML = '';
        if (!list.length) {
            self.requests.appendChild(h('div', { class: 'jsk-empty', text: 'Nothing yet. Search above and pick an album.' }));
            return;
        }

        list.forEach(function (r) {
            var total = 0;
            var done = 0;
            var counts = { ok: 0 };
            r.files.forEach(function (f) {
                total += f.size || 0;
                var finished = (f.state || '').indexOf('Succeeded') >= 0;
                done += finished ? (f.size || 0) : (f.bytesTransferred || 0);
                if (finished) {
                    counts.ok++;
                }
            });
            var percent = r.status === 'Done' ? 100 : (total ? Math.min(100, Math.round(done * 100 / total)) : 0);

            var detail;
            if (r.status === 'Queued') {
                var places = r.files.map(function (f) { return f.placeInQueue; }).filter(function (p) { return p > 0; });
                detail = 'Waiting for ' + r.username + (places.length ? ' \u00b7 place in queue ' + Math.min.apply(null, places) : '');
            } else if (r.status === 'Downloading') {
                detail = counts.ok + ' of ' + plural(r.files.length, 'file') + ' \u00b7 ' + size(done) + ' of ' + size(total);
            } else if (r.status === 'Done') {
                detail = r.destination ? 'In your library: ' + r.destination : 'In your library';
            } else {
                detail = counts.ok + ' of ' + plural(r.files.length, 'file') + ' downloaded';
            }

            var actions = [];
            function act(label, path, method, primary) {
                actions.push(h('button', {
                    class: 'jsk-small' + (primary ? ' jsk-primary' : ''),
                    text: label,
                    onclick: function (e) {
                        e.target.disabled = true;
                        api(method || 'POST', path).then(function () {
                            self.refreshRequests();
                        }).catch(function (error) {
                            e.target.disabled = false;
                            self.setStatus(error.message, 'error');
                        });
                    }
                }));
            }

            var base = 'Jellyseek/Requests/' + encodeURIComponent(r.id);
            if (r.status === 'Queued' || r.status === 'Downloading') {
                act('Cancel', base + '/Cancel');
            } else if (r.status === 'Failed') {
                act('Retry', base + '/Retry', 'POST', true);
                if (counts.ok > 0) {
                    act('Import what finished', base + '/Import');
                }

                act('Remove', base, 'DELETE');
            } else if (r.status !== 'Importing') {
                act('Remove', base, 'DELETE');
            }

            var failedNames = r.files
                .filter(function (f) { return /Errored|Rejected|TimedOut|Cancelled|Aborted|Failed/.test(f.state || ''); })
                .slice(0, 3)
                .map(function (f) { return f.filename.split('\\').pop() + ' (' + stateLabel(f.state) + ')'; });

            self.requests.appendChild(h('div', { class: 'jsk-card' }, [
                h('div', { class: 'jsk-main' }, [
                    h('div', { class: 'jsk-row' }, [
                        h('span', { class: 'jsk-title', text: r.title }),
                        h('span', { class: 'jsk-pill ' + r.status, text: r.status }),
                        r.quality ? h('span', { class: 'jsk-badge', text: r.quality }) : null
                    ]),
                    (r.status === 'Queued' || r.status === 'Downloading' || r.status === 'Importing')
                        ? h('div', { class: 'jsk-bar' }, [h('div', { style: 'width:' + percent + '%' })])
                        : null,
                    h('div', { class: 'jsk-meta', text: detail }),
                    r.message ? h('div', { class: 'jsk-meta' + (r.status === 'Failed' ? ' jsk-error' : ''), text: r.message }) : null,
                    failedNames.length ? h('div', { class: 'jsk-tracks', text: 'Failed: ' + failedNames.join(', ') }) : null,
                    self.status && self.status.isAdmin && r.requestedBy
                        ? h('div', { class: 'jsk-tracks', text: 'Requested by ' + r.requestedBy + ' \u00b7 from ' + r.username })
                        : null
                ]),
                h('div', { class: 'jsk-actions' }, actions)
            ]));
        });
    };

    // ---------- settings (admins) ----------

    View.prototype.renderSettings = function (open) {
        var self = this;
        var fields = {};
        var testList = h('ul', { class: 'jsk-checks' });
        var saveStatus = h('span', { class: 'jsk-status', role: 'status' });
        var libraries = h('datalist', { id: 'jsk-library-paths' });

        function row(label, input, help) {
            return [h('label', { text: label }), input, help ? h('div', { class: 'jsk-help', text: help }) : null];
        }

        fields.slskdUrl = h('input', { type: 'text', placeholder: 'http://localhost:5030' });
        fields.slskdApiKey = h('input', { type: 'password', autocomplete: 'off' });
        fields.downloadsPath = h('input', { type: 'text', placeholder: '/data/slskd/downloads' });
        fields.libraryPath = h('input', { type: 'text', placeholder: '/data/music', list: 'jsk-library-paths' });
        fields.minimumQuality = h('select', {}, [
            h('option', { value: 'any', text: 'Anything (best first)' }),
            h('option', { value: 'lossy256', text: 'At least 256 kbps' }),
            h('option', { value: 'lossless', text: 'Lossless only' })
        ]);
        fields.searchTimeoutSeconds = h('input', { type: 'number', min: '5', max: '120' });
        fields.maxResults = h('input', { type: 'number', min: '5', max: '500' });
        fields.organizeByTags = h('input', { type: 'checkbox' });
        fields.showButton = h('input', { type: 'checkbox' });
        fields.allowNonAdmins = h('input', { type: 'checkbox' });
        fields.cleanUpTransfers = h('input', { type: 'checkbox' });

        var form = h('div', { class: 'jsk-form' }, [].concat(
            row('slskd URL', fields.slskdUrl, 'The address Jellyfin uses to reach slskd.'),
            row('slskd API key', fields.slskdApiKey, 'A key from slskd\'s config with the readwrite role.'),
            row('slskd downloads folder', fields.downloadsPath, 'slskd\'s completed downloads folder, as the Jellyfin server sees it.'),
            row('Library folder', fields.libraryPath, 'Where finished albums go. It must be inside a Jellyfin music library.'),
            row('Minimum quality', fields.minimumQuality),
            row('Search time (seconds)', fields.searchTimeoutSeconds),
            row('Maximum results', fields.maxResults),
            row('File albums as Artist / Album', fields.organizeByTags, 'Uses the files\' tags. Otherwise the folder keeps the name it had on Soulseek.'),
            row('Jellyseek button in the web interface', fields.showButton, 'Needs the File Transformation plugin (restart Jellyfin after installing it).'),
            row('Let non-admin users request music', fields.allowNonAdmins, 'They only see their own downloads.'),
            row('Clear finished transfers from slskd', fields.cleanUpTransfers)
        ));

        var save = h('button', { class: 'jsk-primary', text: 'Save' });
        var test = h('button', { text: 'Test connection' });

        save.addEventListener('click', function () {
            save.disabled = true;
            var body = {};
            Object.keys(fields).forEach(function (key) {
                var el = fields[key];
                body[key] = el.type === 'checkbox' ? el.checked : (el.type === 'number' ? Number(el.value) : el.value);
            });
            api('POST', 'Jellyseek/Config', body).then(function () {
                save.disabled = false;
                saveStatus.textContent = 'Saved.';
                saveStatus.className = 'jsk-status jsk-ok';
                self.banner.innerHTML = '';
            }).catch(function (error) {
                save.disabled = false;
                saveStatus.textContent = error.message;
                saveStatus.className = 'jsk-status jsk-error';
            });
        });

        test.addEventListener('click', function () {
            test.disabled = true;
            testList.innerHTML = '';
            testList.appendChild(h('li', { text: 'Checking\u2026 (save first if you changed anything)' }));
            api('POST', 'Jellyseek/Test').then(function (checks) {
                test.disabled = false;
                testList.innerHTML = '';
                checks.forEach(function (c) {
                    testList.appendChild(h('li', { class: c.ok ? 'jsk-ok' : 'jsk-error', text: (c.ok ? '\u2713 ' : '\u2717 ') + c.name + ': ' + c.detail }));
                });
            }).catch(function (error) {
                test.disabled = false;
                testList.innerHTML = '';
                testList.appendChild(h('li', { class: 'jsk-error', text: error.message }));
            });
        });

        var details = h('details', { open: open }, [
            h('summary', { text: 'Settings' }),
            form,
            libraries,
            h('div', { class: 'jsk-row', style: 'margin-top:1em' }, [save, test, saveStatus]),
            testList
        ]);
        self.settingsHost.appendChild(details);

        api('GET', 'Jellyseek/Config').then(function (config) {
            Object.keys(fields).forEach(function (key) {
                var el = fields[key];
                if (el.type === 'checkbox') {
                    el.checked = !!config[key];
                } else if (config[key] !== undefined && config[key] !== null) {
                    el.value = config[key];
                }
            });
        }).catch(function (error) {
            saveStatus.textContent = error.message;
            saveStatus.className = 'jsk-status jsk-error';
        });

        // Suggest the folders of the server's music libraries.
        api('GET', 'Library/VirtualFolders').then(function (folders) {
            (folders || []).forEach(function (folder) {
                if ((folder.CollectionType || '').toLowerCase() !== 'music') {
                    return;
                }

                (folder.Locations || []).forEach(function (location) {
                    libraries.appendChild(h('option', { value: location }));
                });
            });
        }).catch(function () { /* suggestions only */ });
    };

    // ---------- overlay and button ----------

    var views = [];

    function mount(root, options) {
        unmount(root);
        var view = new View(root, options);
        views.push(view);
        view.start();
        return view;
    }

    function unmount(root) {
        views = views.filter(function (view) {
            if (view.root === root) {
                view.stop();
                return false;
            }

            return true;
        });
    }

    function openOverlay() {
        injectStyle();
        if (document.querySelector('.jsk-overlay')) {
            return;
        }

        var panel = h('div', { class: 'jsk-panel', role: 'dialog', 'aria-modal': 'true', 'aria-label': 'Jellyseek' });
        var overlay = h('div', { class: 'jsk-overlay' }, [panel]);
        var host = h('div');

        function close() {
            unmount(host);
            overlay.remove();
            document.removeEventListener('keydown', onKey);
        }

        function onKey(e) {
            if (e.key === 'Escape') {
                close();
            }
        }

        panel.appendChild(h('button', { class: 'jsk-close', 'aria-label': 'Close', text: '\u00d7', onclick: close }));
        panel.appendChild(host);
        overlay.addEventListener('click', function (e) {
            if (e.target === overlay) {
                close();
            }
        });
        document.addEventListener('keydown', onKey);
        document.body.appendChild(overlay);
        mount(host, { settings: false });
    }

    // Is the element actually on screen and not covered by something else?
    function isShown(el) {
        if (!el || !el.isConnected) {
            return false;
        }

        var rect = el.getBoundingClientRect();
        if (rect.width < 2 || rect.height < 2) {
            return false;
        }

        var style = window.getComputedStyle(el);
        if (style.visibility === 'hidden' || style.display === 'none' || Number(style.opacity) === 0) {
            return false;
        }

        var x = rect.left + rect.width / 2;
        var y = rect.top + rect.height / 2;
        if (x < 0 || y < 0 || x > window.innerWidth || y > window.innerHeight) {
            return false;
        }

        var hit = document.elementFromPoint(x, y);
        return !!hit && (hit === el || el.contains(hit));
    }

    function firstShown(selector) {
        var list = document.querySelectorAll(selector);
        for (var i = 0; i < list.length; i++) {
            if (isShown(list[i])) {
                return list[i];
            }
        }

        return null;
    }

    function removeFab() {
        var fab = document.querySelector('.jsk-fab');
        if (fab) {
            fab.remove();
        }
    }

    function onVideoPage() {
        return /\/video\b/.test(window.location.hash || '') || !!document.fullscreenElement;
    }

    // Put the button in the visible header, next to the search button. Only the classic header is used;
    // nodes are never inserted into the React app bar.
    function placeButton() {
        var existing = document.querySelector('.jsk-headerbtn');
        if (existing && isShown(existing)) {
            removeFab();
            return true;
        }

        if (existing) {
            existing.remove();
        }

        var button = h('button', {
            class: 'jsk-headerbtn headerButton',
            type: 'button',
            title: 'Jellyseek',
            'aria-label': 'Jellyseek',
            onclick: openOverlay
        });
        button.innerHTML = ICON;

        var search = firstShown('.skinHeader .headerSearchButton, .headerRight .headerSearchButton');
        if (search && search.parentNode) {
            search.parentNode.insertBefore(button, search);
        } else {
            var container = firstShown('.skinHeader .headerRight');
            if (!container) {
                return false;
            }

            container.insertBefore(button, container.firstChild);
        }

        if (!isShown(button)) {
            button.remove();
            return false;
        }

        removeFab();
        return true;
    }

    function placeFloatingButton() {
        if (onVideoPage()) {
            removeFab();
            return;
        }

        if (document.querySelector('.jsk-fab')) {
            return;
        }

        var fab = h('button', { class: 'jsk-fab', type: 'button', title: 'Jellyseek', 'aria-label': 'Jellyseek', onclick: openOverlay });
        fab.innerHTML = ICON;
        document.body.appendChild(fab);
    }

    var buttonStarted = false;

    function startButton() {
        if (buttonStarted) {
            return;
        }

        buttonStarted = true;
        injectStyle();

        function enable() {
            var misses = 0;
            function tick() {
                if (placeButton()) {
                    misses = 0;
                    return;
                }

                // The header can be briefly hidden while pages change, so wait a few checks before
                // falling back to the round button in the corner.
                misses++;
                if (misses >= 3) {
                    placeFloatingButton();
                }
            }

            tick();
            window.setInterval(tick, 1500);
        }

        // Wait until someone is signed in, then ask the server whether to show the button.
        function check() {
            if (!token()) {
                window.setTimeout(check, 3000);
                return;
            }

            api('GET', 'Jellyseek/Status').then(function (status) {
                if (status && status.allowed && status.showButton) {
                    enable();
                }
            }).catch(function (error) {
                if (error.status === 401) {
                    window.setTimeout(check, 5000);
                }
            });
        }

        check();
    }

    window.Jellyseek = {
        loaded: true,
        mount: mount,
        unmount: unmount,
        open: openOverlay
    };

    // Loaded into the whole web client (through File Transformation): add the button.
    var current = document.currentScript;
    if (current && /Jellyseek\/ClientScript/.test(current.src || '') && !document.getElementById('JellyseekPage')) {
        if (document.readyState === 'loading') {
            document.addEventListener('DOMContentLoaded', startButton);
        } else {
            startButton();
        }
    }
})();
