import Foundation
struct Product: Codable, Identifiable, Hashable {
 var id: String
 var name: String
 var price: Int
 var stock: Int
 var image: String
}
struct Order: Codable, Identifiable {
 var id: String
 var total: Int
 var status: String
 var code: String
}
struct API {
 var base: String
 var token: String = ""
 func call<T: Decodable>(_ path: String, method: String = "GET", body: Data? = nil) async throws -> T {
 guard let url = URL(string: base + path) else { throw URLError(.badURL) }
 var r = URLRequest(url: url); r.httpMethod = method; r.httpBody = body
 r.setValue("application/json", forHTTPHeaderField: "Content-Type")
 if !token.isEmpty { r.setValue("Bearer " + token, forHTTPHeaderField: "Authorization") }
 let (data,response) = try await URLSession.shared.data(for:r)
 guard let h = response as? HTTPURLResponse, (200..<300).contains(h.statusCode) else { throw URLError(.badServerResponse) }
 return try JSONDecoder().decode(T.self,from:data)
 }
}
