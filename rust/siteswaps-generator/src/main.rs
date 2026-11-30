use siteswaps_generator::{generate_request, Config, Request};
use std::env;
use std::io::Read;
fn main() {
    let a: Vec<String> = env::args().collect();
    let request = if a.get(1).is_some_and(|v| v == "--json") {
        let mut body = String::new();
        std::io::stdin().read_to_string(&mut body).unwrap();
        serde_json::from_str::<Request>(&body).unwrap()
    } else {
        if a.len() < 6 {
            eprintln!("usage: siteswaps-gen PERIOD BALLS MIN MAX LIMIT");
            std::process::exit(2);
        }
        Request {
            config: Config {
                period: a[1].parse().unwrap(),
                balls: a[2].parse().unwrap(),
                min: a[3].parse().unwrap(),
                max: a[4].parse().unwrap(),
                limit: a[5].parse().unwrap(),
                timeout_ms: 15_000,
            },
            filter: None,
        }
    };
    let start = std::time::Instant::now();
    let rows = generate_request(&request);
    for r in &rows {
        println!(
            "{}",
            r.iter().map(i32::to_string).collect::<Vec<_>>().join(",")
        );
    }
    eprintln!(
        "count={} elapsed_us={}",
        rows.len(),
        start.elapsed().as_micros()
    );
}
