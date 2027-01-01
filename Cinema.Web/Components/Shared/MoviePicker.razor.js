export function observe(scrollContainer, sentinel, dotNetRef) {
    const observer = new IntersectionObserver(
        (entries) => {
            if (entries.some((entry) => entry.isIntersecting)) {
                dotNetRef.invokeMethodAsync("LoadMore");
            }
        },
        {
            root: scrollContainer,
            rootMargin: "0px 0px 100px 0px"
        }
    );

    observer.observe(sentinel);

    return {
        dispose() {
            observer.disconnect();
        }
    };
}
