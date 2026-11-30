use leptos::mount::mount_to;
use leptos::prelude::*;
use leptos_router::{
    components::{A, Route, Router, Routes},
    path,
};
use wasm_bindgen::JsCast;
mod details;
mod settings;
mod siteswap_lab;
mod wizard;
use details::DetailsPage;
use settings::SettingsPage;
use siteswap_lab::SiteswapLabPage;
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

    view! {
        <Router>
            <div class="app-shell">
                <header class="app-header">
                    <div class="header-inner">
                        <A href="/" exact=true>
                            <img src="public/assets/passing-zone-logo.svg" width="42" height="42" alt="" />
                            <span class="brand-copy">
                                <strong>"Passing Zone"</strong>
                                <span>"Siteswap Generator"</span>
                            </span>
                        </A>
                        <button
                            type="button"
                            class="menu-toggle"
                            aria-label="Toggle navigation"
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
                            aria-label="Primary navigation"
                            on:click=move |_| close_menu()
                        >
                            <A href="/" exact=true>"Generator"</A>
                            <A href="/feeding">"Feeding"</A>
                            <A href="/siteswap-lab">"Siteswap Lab"</A>
                            <A href="/causal-diagram-editor">"Diagram editor"</A>
                            <A href="/transitionGraph">"Transition graph"</A>
                            <A href="/Settings">"Settings"</A>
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
                    <p>"Juggling pattern tools"</p>
                </footer>
            </div>
        </Router>
    }
}

#[component]
fn FeedingPage() -> impl IntoView {
    view! { <RoutePlaceholder title="Feeding" description="Feeding pattern generation and arrangement are not ported yet." /> }
}

#[component]
fn DiagramEditorPage() -> impl IntoView {
    view! { <RoutePlaceholder title="Causal diagram editor" description="The interactive causal diagram editor is not ported yet." /> }
}

#[component]
fn TransitionGraphPage() -> impl IntoView {
    view! { <RoutePlaceholder title="Transition graph" description="Transition graph generation and interactive visualization are not ported yet." /> }
}

#[component]
fn NotFoundPage() -> impl IntoView {
    view! {
        <section class="route-placeholder">
            <p class="eyebrow">"404"</p>
            <h1>"Page not found"</h1>
            <p>"That address does not match an application route."</p>
            <a href="/" class="primary-link">"Go to the generator"</a>
        </section>
    }
}

#[component]
fn RoutePlaceholder(title: &'static str, description: &'static str) -> impl IntoView {
    view! {
        <section class="route-placeholder">
            <p class="eyebrow">"Siteswap tools"</p>
            <h1>{title}</h1>
            <p>{description}</p>
            <p class="scaffold-note">"Rust frontend scaffold — this route is not functionally ported yet."</p>
        </section>
    }
}
