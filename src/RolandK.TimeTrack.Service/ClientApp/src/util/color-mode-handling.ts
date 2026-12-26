function applyTheme(dark: boolean) {
    const root = document.documentElement
    root.setAttribute('data-bs-theme', dark ? 'dark' : 'light')
    root.classList.toggle('p-color-mode-dark', dark)
}

export function handleColorMode() {
    const systemDark = window.matchMedia('(prefers-color-scheme: dark)')
    const followSystem = () => applyTheme(systemDark.matches)

    followSystem()
    systemDark.addEventListener('change', event => applyTheme(event.matches))

    // Recheck after switching apps or restoring a page from the back/forward cache.
    window.addEventListener('focus', followSystem)
    window.addEventListener('pageshow', followSystem)
    document.addEventListener('visibilitychange', followSystem)
}
