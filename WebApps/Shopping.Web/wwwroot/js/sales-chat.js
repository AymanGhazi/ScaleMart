(function () {
    function init() {
        var widget = document.getElementById('sales-chat-widget');
        var header = document.getElementById('sales-chat-header');
        var body = document.getElementById('sales-chat-body');
        var messagesEl = document.getElementById('sales-chat-messages');
        var input = document.getElementById('sales-chat-input');
        var sendBtn = document.getElementById('sales-chat-send');
        var chevron = document.getElementById('sales-chat-chevron-icon');

        if (!widget || !header || !body || !messagesEl || !input || !sendBtn) return;

        var expanded = false;

        function setExpanded(open) {
            expanded = open;
            header.setAttribute('aria-expanded', open ? 'true' : 'false');
            body.hidden = !open;
            widget.classList.toggle('sales-chat-expanded', open);
            if (chevron) {
                chevron.className = open ? 'fa fa-chevron-down' : 'fa fa-chevron-up';
            }
            if (open) input.focus();
        }

        function escapeHtml(t) {
            return String(t).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
        }

        function formatAgentMessage(text) {
            var t = escapeHtml(text);
            t = t.replace(/(Link:\s*)(https?:\/\/\S+)/gi, function (_, prefix, url) {
                return prefix + '<a target="_blank" rel="noopener noreferrer" href="' + url + '">' + url + '</a>';
            });
            t = t.replace(/(Link:\s*)(\/product\/[0-9a-fA-F-]{36})/gi, function (_, prefix, path) {
                return prefix + '<a href="' + path + '">' + path + '</a>';
            });
            return t.replace(/\n/g, '<br />');
        }

        function appendMessage(author, text) {
            var row = document.createElement('div');
            row.className = 'sales-chat-msg sales-chat-msg-' + author;
            var bubble = document.createElement('div');
            bubble.className = 'sales-chat-bubble';
            if (author === 'agent') {
                bubble.innerHTML = formatAgentMessage(text);
            } else {
                bubble.textContent = text;
            }
            row.appendChild(bubble);
            messagesEl.appendChild(row);
            messagesEl.scrollTop = messagesEl.scrollHeight;
        }

        appendMessage('agent', 'Welcome! Ask anything about our products.');

        header.addEventListener('click', function () { setExpanded(!expanded); });
        header.addEventListener('keydown', function (e) {
            if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                setExpanded(!expanded);
            }
        });

        function send() {
            var text = (input.value || '').trim();
            if (!text) return;

            sendBtn.disabled = true;
            appendMessage('user', text);
            input.value = '';

            fetch('/api/support-chat', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
                body: JSON.stringify({ message: text })
            })
                .then(function (res) { return res.json().catch(function () { return {}; }); })
                .then(function (data) {
                    var reply = (data && data.reply) ? String(data.reply) : 'No response.';
                    appendMessage('agent', reply);
                })
                .catch(function () {
                    appendMessage('agent', 'Could not connect to sales support. Please try again later.');
                })
                .finally(function () {
                    sendBtn.disabled = false;
                    input.focus();
                });
        }

        sendBtn.addEventListener('click', send);
        input.addEventListener('keydown', function (e) {
            if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                send();
            }
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
