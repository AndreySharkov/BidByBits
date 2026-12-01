#!/usr/bin/env python3
"""Test suite for BidByBits Item API"""
import requests
import json
import sys

BASE = "http://localhost:5121/api"
PASS = 0
FAIL = 0

def test(name, fn):
    global PASS, FAIL
    try:
        result = fn()
        if result:
            print(f"  ✅ {name}")
            PASS += 1
        else:
            print(f"  ❌ {name}")
            FAIL += 1
    except Exception as e:
        print(f"  ❌ {name}: {e}")
        FAIL += 1

print("=== Register + Login ===")
def test_register():
    r = requests.post(f"{BASE}/auth/register", json={
        "email": f"test_{PASS}_{FAIL}@example.com",
        "password": "TestPass123",
        "displayName": "Test Seller",
        "role": "Seller"
    })
    return r.status_code == 200 and "token" in r.json()

def test_login():
    r = requests.post(f"{BASE}/auth/login", json={
        "email": "test_0_0@example.com",
        "password": "TestPass123"
    })
    return r.status_code == 200 and "token" in r.json()

test("Register new user", test_register)
test("Login", test_login)

# Get token from login
r = requests.post(f"{BASE}/auth/login", json={
    "email": "test_0_0@example.com",
    "password": "TestPass123"
})
TOKEN = r.json()["token"]
HEADERS = {"Authorization": f"Bearer {TOKEN}"}

print("\n=== Categories ===")
def test_categories():
    r = requests.get(f"{BASE}/items/categories")
    return r.status_code == 200 and isinstance(r.json(), list)

test("GET /categories", test_categories)

print("\n=== Create Items ===")
def test_create_auction():
    r = requests.post(f"{BASE}/items", headers=HEADERS, data={
        "Title": "Vintage Camera Auction Test",
        "Description": "A beautiful vintage camera for auction",
        "CategoryId": 1,
        "Type": "Auction",
        "Condition": "Used",
        "StartPrice": "25.00",
        "BuyItNowPrice": "100.00",
        "BestOfferEnabled": "true",
        "Duration": "SevenDays",
        "ShippingType": "FlatRate",
        "ShippingCost": "5.99",
        "ReturnPolicy": "MoneyBack",
        "ReturnDays": "30"
    })
    return r.status_code == 201 and "id" in r.json()

def test_create_fixed():
    r = requests.post(f"{BASE}/items", headers=HEADERS, data={
        "Title": "Fixed Price Test Item",
        "Description": "A simple fixed price listing",
        "CategoryId": 1,
        "Type": "FixedPrice",
        "Condition": "New",
        "StartPrice": "49.99",
        "ShippingType": "Free",
        "ReturnPolicy": "MoneyBack"
    })
    return r.status_code == 201 and "id" in r.json()

def test_create_reserve():
    r = requests.post(f"{BASE}/items", headers=HEADERS, data={
        "Title": "Item With Reserve Price",
        "Description": "Has a hidden reserve",
        "CategoryId": 1,
        "Type": "Auction",
        "Condition": "Refurbished",
        "StartPrice": "10.00",
        "ReservePrice": "50.00",
        "BestOfferEnabled": "true",
        "Duration": "ThreeDays"
    })
    return r.status_code == 201 and "id" in r.json()

test("Create auction item", test_create_auction)
test("Create fixed price item", test_create_fixed)
test("Create item with reserve price", test_create_reserve)

print("\n=== Get Items ===")
def test_get_item():
    r = requests.get(f"{BASE}/items/1")
    return r.status_code == 200 and r.json()["title"] == "Vintage Camera Auction Test"

def test_get_not_found():
    r = requests.get(f"{BASE}/items/99999")
    return r.status_code == 404

test("GET item by ID", test_get_item)
test("GET non-existent item → 404", test_get_not_found)

print("\n=== Update Item ===")
def test_update():
    r = requests.put(f"{BASE}/items/1", headers=HEADERS, data={
        "Title": "Updated Camera Listing",
        "Description": "Updated description with more details"
    })
    return r.status_code == 200 and r.json()["title"] == "Updated Camera Listing"

def test_update_unauthorized():
    # Try to update someone else's item (user ID 999)
    r = requests.put(f"{BASE}/items/1", headers={"Authorization": "Bearer fake"}, data={"Title": "Hacked"})
    return r.status_code in [401, 400]

test("Update item title", test_update)
test("Update without auth → rejected", test_update_unauthorized)

print("\n=== Delete Item ===")
def test_delete():
    r = requests.delete(f"{BASE}/items/3", headers=HEADERS)
    return r.status_code == 204

test("Delete item", test_delete)

print("\n=== Search & Browse ===")
def test_search():
    r = requests.get(f"{BASE}/items?q=vintage&page=1&pageSize=5")
    return r.status_code == 200 and "items" in r.json()

def test_filter_type():
    r = requests.get(f"{BASE}/items?type=Auction&sortBy=newest")
    return r.status_code == 200

def test_price_sort():
    r = requests.get(f"{BASE}/items?sortBy=price_asc&page=1&pageSize=5")
    return r.status_code == 200

test("Search by keyword", test_search)
test("Filter by type (Auction)", test_filter_type)
test("Sort by price ascending", test_price_sort)

print("\n=== User Items ===")
def test_user_items():
    r = requests.get(f"{BASE}/items/user/1?page=1&pageSize=10")
    return r.status_code == 200 and isinstance(r.json(), list)

test("Get user's items", test_user_items)

print("\n=== Validation Tests ===")
def test_empty_title():
    r = requests.post(f"{BASE}/items", headers=HEADERS, data={
        "Title": "",
        "CategoryId": 1,
        "Type": "FixedPrice",
        "Condition": "New",
        "StartPrice": "1.00"
    })
    return r.status_code == 400

def test_invalid_price():
    r = requests.post(f"{BASE}/items", headers=HEADERS, data={
        "Title": "Bad Price Item",
        "CategoryId": 1,
        "Type": "FixedPrice",
        "Condition": "New",
        "StartPrice": "-5.00"
    })
    return r.status_code == 400

def test_buyitnow_less_than_start():
    r = requests.post(f"{BASE}/items", headers=HEADERS, data={
        "Title": "Bad BuyItNow",
        "CategoryId": 1,
        "Type": "Auction",
        "Condition": "New",
        "StartPrice": "100.00",
        "BuyItNowPrice": "50.00"
    })
    return r.status_code == 400

test("Empty title → 400", test_empty_title)
test("Negative price → 400", test_invalid_price)
test("BuyItNow < StartPrice → 400", test_buyitnow_less_than_start)

print(f"\n{'='*40}")
print(f"Results: {PASS} passed, {FAIL} failed out of {PASS+FAIL} tests")
if FAIL == 0:
    print("🎉 All tests passed!")
else:
    print(f"⚠️  {FAIL} test(s) failed")
    sys.exit(1 if FAIL > 0 else 0)
