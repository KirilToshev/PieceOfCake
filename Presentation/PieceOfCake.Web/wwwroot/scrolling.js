// Tells Layout/EndOfList.razor when people scroll near the end of a list.

// The next page starts to load this far before the end, so people rarely have to wait for it.
const distance = '600px';

export function watch(end, component) {
    const observer = new IntersectionObserver(entries => {
        // The last one says how it is now.
        if (entries.at(-1).isIntersecting) {
            component.invokeMethodAsync('ReachAsync');
        }
    }, { rootMargin: `0px 0px ${distance} 0px` });
    observer.observe(end);

    return {
        // The browser only tells about changes. When the end is still near after a page has loaded, this makes it tell again.
        lookAgain() {
            observer.unobserve(end);
            observer.observe(end);
        },
        stop() {
            observer.disconnect();
        }
    };
}
