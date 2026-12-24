let mediaToTrack;
let trackedMedia;
let readyTimer;
let pointRequest;
const boardLoadId = Date.now().toString(36) + Math.random().toString(36).slice(2);

window.chrome.webview.addEventListener('message', ({ data }) => {
    if (data?.type === 'hostReady' && data.id === boardLoadId) {
        clearInterval(readyTimer);
    } else if (data?.type === 'appealNotice') {
        document.getElementById('appeal-notice')?.remove();
        const notice = document.createElement('div');
        notice.id = 'appeal-notice';
        notice.setAttribute('role', 'status');
        notice.textContent = `Оспорил: ${data.playerName}`;
        document.body.append(notice);
        window.setTimeout(() => notice.remove(), 5_000);
    } else if (data?.type === 'pointInput') {
        pointRequest = data.requestId;
        document.body.classList.toggle('choosing-image-point', Boolean(pointRequest));
    } else if (data?.type === 'pointSolution') {
        showPointSolution(data.points);
    } else if (data?.type === 'pointRegion') {
        showPointSolution([], data.region);
    } else if (data?.type === 'trackMediaCompletion') {
        mediaToTrack = data.contentType;
        trackedMedia = undefined;
    } else if (data?.type === 'content' && mediaToTrack) {
        const media = data.content.findLast(item => item.type === mediaToTrack);
        if (media) {
            trackedMedia = media;
            mediaToTrack = undefined;
        }
    }
});

globalThis.siGameThemesFinished = () => window.chrome.webview.postMessage({ type: 'gameThemesFinished' });

function showPointSolution(points, region) {
    const image = document.querySelector('#table img.inGameImg');
    if (!image) {
        return;
    }

    const rect = image.getBoundingClientRect();
    const markers = [];
    if (region) {
        const marker = document.createElement('span');
        marker.className = 'right-image-region';
        marker.style.left = `${rect.left + rect.width * region.left}px`;
        marker.style.top = `${rect.top + rect.height * region.top}px`;
        marker.style.width = `${rect.width * (region.right - region.left)}px`;
        marker.style.height = `${rect.height * (region.bottom - region.top)}px`;
        document.body.append(marker);
        markers.push(marker);
    }
    for (const point of points) {
        const [x, y] = point.split(',').map(Number);
        if (!Number.isFinite(x) || !Number.isFinite(y) || x < 0 || x > 1 || y < 0 || y > 1) {
            continue;
        }

        const marker = document.createElement('span');
        marker.className = 'right-image-point';
        marker.style.left = `${rect.left + rect.width * x}px`;
        marker.style.top = `${rect.top + rect.height * y}px`;
        document.body.append(marker);
        markers.push(marker);
    }

    const removeMarkers = () => markers.forEach(marker => marker.remove());
    const listener = ({ data }) => {
        if (['questionSelected', 'showTable', 'questionEnd', 'stage'].includes(data?.type)) {
            removeMarkers();
            window.chrome.webview.removeEventListener('message', listener);
        }
    };
    window.chrome.webview.addEventListener('message', listener);
    setTimeout(() => {
        removeMarkers();
        window.chrome.webview.removeEventListener('message', listener);
    }, 8_000);
}

globalThis.siHostlessMediaCompleted = function (type, value) {
    if (trackedMedia?.type === type && trackedMedia.value === value) {
        trackedMedia = undefined;
        window.chrome.webview.postMessage({ type: 'mediaCompleted' });
    }
};

try {
    sigame.run('reactHost', {
        selectQuestion: function (themeIndex, questionIndex) {
            window.chrome.webview.postMessage({ type: 'selectQuestion', themeIndex: themeIndex, questionIndex: questionIndex });

            return new Promise(function (resolve) {
                resolve(true);
            });
        },
        deleteTheme: function (themeIndex) {
            window.chrome.webview.postMessage({ type: 'deleteTheme', themeIndex: themeIndex });

            return new Promise(function (resolve) {
                resolve(true);
            });
        },
        sendAnswer: function (answer) {
            window.chrome.webview.postMessage({ type: 'sendAnswer', answer: answer });

            return new Promise(function (resolve) {
                resolve(true);
            });
        },
        selectPlayer: function (playerIndex) {
            window.chrome.webview.postMessage({ type: 'selectPlayer', playerIndex: playerIndex });

            return new Promise(function (resolve) {
                resolve(true);
            });
        },
        mediaLoaded: function () { }
    });

    const announceReady = () => window.chrome.webview.postMessage({ type: 'loaded', id: boardLoadId });
    readyTimer = setInterval(announceReady, 750);
    announceReady();
} catch (e) {
    window.chrome.webview.postMessage({ type: 'loadError', error: e });
}

window.addEventListener('click', function (e) {
    const image = e.target.closest('#table img.inGameImg');
    if (pointRequest && image) {
        const rect = image.getBoundingClientRect();
        window.chrome.webview.postMessage({
            type: 'submitPoint',
            id: pointRequest,
            x: (e.clientX - rect.left) / rect.width,
            y: (e.clientY - rect.top) / rect.height
        });
        return;
    }

    const option = e.target.closest('.answerOption');

    if (option) {
        return;
    }

    window.chrome.webview.postMessage({ type: 'move' });
});

window.addEventListener('keydown', function (e) {
    window.chrome.webview.postMessage({ type: 'keyPressed', key: e.key });
});
