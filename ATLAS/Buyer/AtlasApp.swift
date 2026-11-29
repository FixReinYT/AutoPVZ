import SwiftUI
import CoreImage.CIFilterBuiltins
@main struct AtlasApp: App { var body: some Scene { WindowGroup { Shop() } } }
struct Shop: View {
 @AppStorage("endpoint") var endpoint = "http://localhost:8080"
 @State var products = [Product](); @State var cart = [Product](); @State var orders = [Order]()
 @State var query = ""; @State var error = ""; @State var busy = false
 var api: API { API(base:endpoint) }
 var body: some View {
 TabView {
 NavigationStack {
 List(products.filter { query.isEmpty || $0.name.localizedCaseInsensitiveContains(query) }) { p in
 VStack(alignment:.leading) {
 if let u = URL(string:p.image), !p.image.isEmpty { AsyncImage(url:u) { $0.resizable().scaledToFit() } placeholder: { ProgressView() }.frame(height:100) }
 Text(p.name).font(.headline); Text("\(p.price) ₽")
 Button("В корзину") { cart.append(p) }.disabled(cart.filter{$0.id == p.id}.count >= p.stock)
 }
 }.navigationTitle("ATLAS").searchable(text:$query).refreshable { await load() }.task { await load() }
 }.tabItem { Label("Каталог",systemImage:"bag") }
 NavigationStack {
 List {
 ForEach(Array(cart.enumerated()),id:\.offset) { _,p in Text(p.name + " · \(p.price) ₽") }.onDelete { cart.remove(atOffsets:$0) }
 Text("Итого: \(cart.reduce(0){$0+$1.price}) ₽")
 Button("Тестовый заказ · оплата при получении") { Task { await checkout() } }.disabled(cart.isEmpty || busy)
 }.navigationTitle("Корзина")
 }.tabItem { Label("Корзина",systemImage:"cart") }
 NavigationStack { List(orders) { o in
 VStack(alignment:.leading) { Text(o.id); Text(o.status); Text("Код: " + o.code); QR(code:o.code) }
 }.navigationTitle("Мои заказы") }.tabItem { Label("Заказы",systemImage:"shippingbox") }
 NavigationStack { Form { TextField("Адрес API",text:$endpoint).textInputAutocapitalization(.never).autocorrectionDisabled(); Button("Обновить каталог"){Task{await load()}} }.navigationTitle("Настройки") }.tabItem { Label("Профиль",systemImage:"person") }
 }.alert("Ошибка",isPresented:Binding(get:{!error.isEmpty},set:{if !$0 {error=""}})){Button("OK"){error=""}} message:{Text(error)}
 }
 func load() async { do { products = try await api.call("/products") } catch { self.error=error.localizedDescription } }
 func checkout() async {
 busy=true; defer{busy=false}
 do { let payload = try JSONEncoder().encode(["ids":cart.map{$0.id}]); let order:Order = try await api.call("/orders",method:"POST",body:payload); orders.append(order); cart=[]; await load() } catch { self.error=error.localizedDescription }
 }
}
struct QR: View {
 let code:String
 var body: some View {
 let f=CIFilter.qrCodeGenerator()
 let _ = f.setValue(Data(code.utf8),forKey:"inputMessage")
 if let output=f.outputImage, let cg=CIContext().createCGImage(output,from:output.extent) {
 Image(decorative:cg,scale:1).interpolation(.none).resizable().scaledToFit().frame(width:140,height:140).padding(8).background(.white)
 }
 }
}
