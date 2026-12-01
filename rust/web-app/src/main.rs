use leptos::mount::mount_to;
use leptos::prelude::*;
use leptos_router::{
    components::{A, Route, Router, Routes},
    path,
};
use wasm_bindgen::JsCast;
mod details;
mod diagram_editor;
mod feeding;
mod i18n;
mod settings;
mod siteswap_lab;
mod transition_graph;
mod wizard;
use details::DetailsPage;
use diagram_editor::DiagramEditorPage;
use feeding::FeedingPage;
use i18n::{create_locale, text};
use settings::SettingsPage;
use siteswap_lab::SiteswapLabPage;
use transition_graph::TransitionGraphPage;
use wizard::WizardPage;

fn main() {
    let app_target = web_sys::window()
        .and_then(|window| window.document())
        .and_then(|document| document.get_element_by_id("app"))
        .expect("the HTML shell must provide #app");
    let app_target = app_target
        .dyn_into::<web_sys::HtmlElement>()
        .expect("#app must be an HTML element");
    app_target.set_inner_html("");
    mount_to(app_target, App).forget();
}

#[component]
fn App() -> impl IntoView {
    let (menu_open, set_menu_open) = signal(false);
    let close_menu = move || set_menu_open.set(false);
    let locale = create_locale(settings::current_culture() == "de");
    provide_context(locale);

    view! {
        <Router>
            <div class="app-shell">
                <header class="app-header">
                    <div class="header-inner">
                        <A href="/" exact=true>
                            <img src="public/assets/passing-zone-logo.svg" width="42" height="42" alt="" />
                            <span class="brand-copy">
                                <strong>"Passing Zone"</strong>
                                <span>{text(locale, "Siteswap Generator", "Siteswap-Generator")}</span>
                            </span>
                        </A>
                        <button
                            type="button"
                            class="menu-toggle"
                            aria-label=move || if locale.is_german() { "Navigation umschalten" } else { "Toggle navigation" }
                            aria-controls="primary-navigation"
                            aria-expanded=move || if menu_open.get() { "true" } else { "false" }
                            on:click=move |_| set_menu_open.update(|open| *open = !*open)
                        >
                            <span aria-hidden="true">"☰"</span>
                        </button>
                        <nav
                            id="primary-navigation"
                            class="primary-navigation"
                            class:open=move || menu_open.get()
                            aria-label=move || if locale.is_german() { "Hauptnavigation" } else { "Primary navigation" }
                            on:click=move |_| close_menu()
                        >
                            <A href="/" exact=true>{text(locale, "Generator", "Generator")}</A>
                            <A href="/feeding">{text(locale, "Feeding", "Feeding")}</A>
                            <A href="/siteswap-lab">{text(locale, "Siteswap Lab", "Siteswap-Labor")}</A>
                            <A href="/causal-diagram-editor">{text(locale, "Diagram editor", "Diagrammeditor")}</A>
                            <A href="/transitionGraph">{text(locale, "Transition graph", "Übergangsgraph")}</A>
                            <A href="/Settings">{text(locale, "Settings", "Einstellungen")}</A>
                        </nav>
                    </div>
                </header>
                <main id="main-content" class="app-main">
                    <Routes fallback=|| view! { <NotFoundPage /> }>
                        <Route path=path!("/") view=WizardPage />
                        <Route path=path!("/wizard") view=WizardPage />
                        <Route path=path!("/feeding") view=FeedingPage />
                        <Route path=path!("/siteswap-lab") view=SiteswapLabPage />
                        <Route path=path!("/Settings") view=SettingsPage />
                        <Route path=path!("/details") view=DetailsPage />
                        <Route path=path!("/causal-diagram-editor") view=DiagramEditorPage />
                        <Route path=path!("/transitionGraph") view=TransitionGraphPage />
                    </Routes>
                </main>
                <footer class="app-footer">
                    <p>{text(locale, "Juggling pattern tools", "Jongliermuster-Werkzeuge")}</p>
                </footer>
            </div>
        </Router>
    }
}

#[component]
fn NotFoundPage() -> impl IntoView {
    let locale = i18n::use_locale();
    view! {
        <section class="route-placeholder">
            <p class="eyebrow">"404"</p>
            <h1>{text(locale, "Page not found", "Seite nicht gefunden")}</h1>
            <p>{text(locale, "That address does not match an application route.", "Diese Adresse gehört zu keiner Anwendungsseite.")}</p>
            <a href="/" class="primary-link">{text(locale, "Go to the generator", "Zum Generator")}</a>
        </section>
    }
}
